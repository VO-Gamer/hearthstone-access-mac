/*
 * Launcher for the Hearthstone Access for Mac app bundles.
 *
 * It's a small compiled program rather than a script so that macOS treats what it runs as this app
 * (for example when asking for permission to change Hearthstone.app) instead of as bash.
 *
 * App mode (default): runs Contents/Resources/launch.sh with /bin/bash, passing the arguments on, and
 * waits for it to finish.
 *
 * Watch mode (--watch FILE): runs "launch.sh check" once, then again every time FILE or its folder
 * changes. It waits with kqueue, so it uses no processor time while nothing happens, and also checks
 * every five minutes in case a change was missed.
 *
 * It's built without the macOS SDK, so it declares the few system functions it uses itself.
 */

typedef int pid_t;
typedef unsigned int uint32_t;
typedef unsigned long size_t;
typedef long ssize_t;
typedef unsigned long uintptr_t;
typedef long intptr_t;

struct timespec { long tv_sec; long tv_nsec; };
struct kevent {
    uintptr_t ident;
    short filter;
    unsigned short flags;
    unsigned int fflags;
    intptr_t data;
    void *udata;
};

extern int _NSGetExecutablePath(char *buf, uint32_t *bufsize);
extern int posix_spawn(pid_t *pid, const char *path, const void *file_actions, const void *attrp,
                       char *const argv[], char *const envp[]);
extern pid_t waitpid(pid_t pid, int *status, int options);
extern int kill(pid_t pid, int sig);
extern void (*signal(int sig, void (*func)(int)))(int);
extern int *__error(void);
extern ssize_t write(int fd, const void *buf, size_t n);
extern int open(const char *path, int oflag, ...);
extern int close(int fd);
extern int kqueue(void);
extern int kevent(int kq, const struct kevent *changelist, int nchanges, struct kevent *eventlist, int nevents,
                  const struct timespec *timeout);
extern int nanosleep(const struct timespec *req, struct timespec *rem);

#define PATH_CAP 4096
#define MAX_ARGS 64
#define EINTR 4
#define SIGHUP 1
#define SIGINT 2
#define SIGTERM 15
#define O_EVTONLY 0x8000
#define EVFILT_VNODE (-4)
#define EV_ADD 0x0001
#define EV_CLEAR 0x0020
#define NOTE_DELETE 0x01
#define NOTE_WRITE 0x02
#define NOTE_EXTEND 0x04
#define NOTE_RENAME 0x20
#define NOTE_REVOKE 0x40

static volatile pid_t g_child = 0;
static volatile int g_stop = 0;

static void on_signal(int sig)
{
    g_stop = 1;
    if (g_child > 0)
        kill(g_child, sig);
}

static size_t text_length(const char *s)
{
    size_t n = 0;
    while (s[n])
        n++;
    return n;
}

static void print_error(const char *s)
{
    write(2, s, text_length(s));
}

/* Appends src to dst (capacity cap). Returns 0, or -1 if it doesn't fit. */
static int append(char *dst, size_t cap, const char *src)
{
    size_t n = text_length(dst);
    size_t i = 0;
    while (src[i]) {
        if (n + 1 >= cap)
            return -1;
        dst[n++] = src[i++];
    }
    dst[n] = 0;
    return 0;
}

static int same_text(const char *a, const char *b)
{
    while (*a && *a == *b) {
        a++;
        b++;
    }
    return *a == *b;
}

static int starts_with(const char *s, const char *prefix)
{
    while (*prefix) {
        if (*s++ != *prefix++)
            return 0;
    }
    return 1;
}

/* Cuts the last "/component" off path. Returns -1 if there's no slash. */
static int cut_last_component(char *path)
{
    size_t n = text_length(path);
    while (n > 0) {
        n--;
        if (path[n] == '/') {
            path[n] = 0;
            return 0;
        }
    }
    return -1;
}

/* Runs /bin/bash with argv, waits for it and returns its exit status. */
static int run_bash(char **argv, char **envp)
{
    pid_t pid = 0;
    int status = 0;
    if (posix_spawn(&pid, "/bin/bash", 0, 0, argv, envp) != 0) {
        print_error("HearthstoneAccess launcher: could not start /bin/bash\n");
        return 127;
    }
    g_child = pid;
    for (;;) {
        pid_t done = waitpid(pid, &status, 0);
        if (done == pid)
            break;
        if (done < 0 && *__error() != EINTR) {
            status = 1 << 8;
            break;
        }
    }
    g_child = 0;
    if ((status & 0x7f) == 0)
        return (status >> 8) & 0xff;
    return 128 + (status & 0x7f);
}

/* (Re)starts watching path for changes. Closing the old descriptor removes its old events. */
static void watch_path(int kq, const char *path, int *fd)
{
    if (*fd >= 0) {
        close(*fd);
        *fd = -1;
    }
    *fd = open(path, O_EVTONLY);
    if (*fd < 0)
        return;
    struct kevent change;
    change.ident = (uintptr_t)*fd;
    change.filter = EVFILT_VNODE;
    change.flags = EV_ADD | EV_CLEAR;
    /* Not NOTE_ATTRIB: reading the file (to check it) mustn't count as a change */
    change.fflags = NOTE_DELETE | NOTE_WRITE | NOTE_EXTEND | NOTE_RENAME | NOTE_REVOKE;
    change.data = 0;
    change.udata = 0;
    if (kevent(kq, &change, 1, 0, 0, 0) < 0) {
        close(*fd);
        *fd = -1;
    }
}

static void pause_for(long seconds, long nanoseconds)
{
    struct timespec t;
    t.tv_sec = seconds;
    t.tv_nsec = nanoseconds;
    nanosleep(&t, 0);
}

static int watch(const char *script, const char *file, char **envp)
{
    static char folder[PATH_CAP];
    char *check_argv[] = { "/bin/bash", (char *)script, "check", 0 };
    struct kevent events[16];
    int kq, file_fd = -1, folder_fd = -1;

    folder[0] = 0;
    if (append(folder, sizeof folder, file) != 0 || cut_last_component(folder) != 0) {
        print_error("HearthstoneAccess launcher: bad --watch path\n");
        return 2;
    }

    kq = kqueue();
    if (kq < 0) {
        print_error("HearthstoneAccess launcher: kqueue failed\n");
        return 1;
    }

    while (!g_stop) {
        /* Watch first, then check, so a change during the check isn't missed */
        watch_path(kq, folder, &folder_fd);
        watch_path(kq, file, &file_fd);
        run_bash(check_argv, envp);
        if (g_stop)
            break;

        struct timespec timeout;
        timeout.tv_sec = 300;
        timeout.tv_nsec = 0;
        int n = kevent(kq, 0, 0, events, 16, &timeout);
        if (n < 0) {
            if (*__error() != EINTR)
                pause_for(1, 0);
            continue;
        }
        if (n == 0)
            continue; /* five minutes without changes: check anyway */

        /* Something changed. Let the writer finish: wait until there's been no change for 50 ms
           (at most about a second), then check. */
        for (int i = 0; i < 20 && !g_stop; i++) {
            struct timespec none;
            none.tv_sec = 0;
            none.tv_nsec = 0;
            pause_for(0, 50000000);
            if (kevent(kq, 0, 0, events, 16, &none) <= 0)
                break;
        }
    }
    return 0;
}

int main(int argc, char **argv, char **envp)
{
    static char script[PATH_CAP];
    char *bash_argv[MAX_ARGS + 3];
    uint32_t size = sizeof script;
    int n = 0;

    signal(SIGTERM, on_signal);
    signal(SIGINT, on_signal);
    signal(SIGHUP, on_signal);

    /* .../Name.app/Contents/MacOS/Name -> .../Name.app/Contents/Resources/launch.sh */
    if (_NSGetExecutablePath(script, &size) != 0 || cut_last_component(script) != 0 ||
        cut_last_component(script) != 0 || append(script, sizeof script, "/Resources/launch.sh") != 0) {
        print_error("HearthstoneAccess launcher: could not find its own location\n");
        return 1;
    }

    if (argc >= 3 && same_text(argv[1], "--watch"))
        return watch(script, argv[2], envp);

    bash_argv[n++] = "/bin/bash";
    bash_argv[n++] = script;
    for (int i = 1; i < argc && n < MAX_ARGS + 2; i++) {
        if (starts_with(argv[i], "-psn_"))
            continue; /* process serial number that very old macOS versions pass to apps */
        bash_argv[n++] = argv[i];
    }
    bash_argv[n] = 0;
    return run_bash(bash_argv, envp);
}
