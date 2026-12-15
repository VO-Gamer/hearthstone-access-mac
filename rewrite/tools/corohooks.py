# Lists hooks on coroutine (IEnumerator) methods and where the game makes them, to spot ones made without being
# started (a prefix then speaks twice). Usage: python3 corohooks.py <clone of the private bundle> rewrite/Mod/hooks.txt
# Prints game code excerpts locally; never share its output (decompiled game code).
import subprocess,re,sys,os
D=sys.argv[1]; hooksfile=sys.argv[2]
def git(*a): return subprocess.run(["git","-C",D]+list(a),capture_output=True,text=True).stdout
files=[f for f in git("ls-tree","-r","--name-only","plain","--","Assembly-CSharp").split() if f.endswith(".cs")]
byname={}
for f in files: byname.setdefault(os.path.basename(f)[:-3],[]).append(f)
src_cache={}
def src(f):
    if f not in src_cache: src_cache[f]=git("show","plain:"+f)
    return src_cache[f]
for l in open(hooksfile):
    p=l.rstrip("\n").split("\t")
    if len(p)<5 or l.startswith("#"): continue
    hid,kind,typ,meth=p[:4]
    cls=typ.split("/")[0].split(".")[-1]
    for f in byname.get(cls,[]):
        s=src(f)
        if re.search(r'IEnumerator\s+'+re.escape(meth)+r'\s*\(',s):
            # call sites across the game
            sites=subprocess.run(["git","-C",D,"grep","-n",r"\b"+meth+r"(","plain","--","Assembly-CSharp"],capture_output=True,text=True).stdout.split("\n")
            sites=[x.split(":",2)[1]+":"+x.split(":",3)[2]+": "+x.split(":",3)[3].strip() for x in sites if x and "IEnumerator "+meth not in x]
            print(f"== {hid} [{kind}] {cls}.{meth} — {len(sites)} call site(s)")
            for x in sites[:8]: print("   "+x[:170])
            break
