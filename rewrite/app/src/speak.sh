#!/bin/bash
# Hearthstone Access for Mac: what the app and the background helper say, in the same voice and at the same speed as
# the mod's system voice (player request, 29 November 2026: the app used macOS's default voice at its slow default
# speed). Like the mod (MacSpeech.ConfigureSystemVoice): VoiceOver's voice while VoiceOver is running, and the speed
# from Accessibility/macos-voice-rate.txt (Shift+F11/F12 in the game), else VoiceOver's speed. Falls back to plain
# /usr/bin/say. Sourced by launch.sh (the apps) and keep-mod-installed.sh (the helper); defines say().

# The JavaScript for osascript (a function, not a here-document inside $(...), which macOS's bash 3.2 misparses)
speaker_js() {
    cat <<'JS'
ObjC.import('AppKit');
ObjC.import('Foundation');
function run(argv) {
    var text = argv[0] || "", rateFile = argv[1] || "";
    if (!text) return "";
    var voiceOver = false;
    try {
        var apps = $.NSWorkspace.sharedWorkspace.runningApplications;
        for (var i = 0; i < apps.count; i++) {
            if (ObjC.unwrap(apps.objectAtIndex(i).bundleIdentifier) === "com.apple.VoiceOver") { voiceOver = true; break; }
        }
    } catch (e) {}
    var voiceId = null, voiceOverWpm = 0;
    if (voiceOver) {
        try {
            var prefs = $.NSUserDefaults.alloc.initWithSuiteName("com.apple.SpeakSelection");
            var selections = ObjC.deepUnwrap(prefs.objectForKey("VoiceOverDefaultVoiceSelections")) || [];
            for (var j = 0; j < selections.length; j++) {
                var s = selections[j];
                if (!s || typeof s !== "object" || Array.isArray(s)) continue;
                voiceId = s.voiceId || s.voiceIdentifier || null;
                var rate = typeof s.rate === "number" ? s.rate : 0.5, min = 175, max = 900;
                if (s.voiceSettings && typeof s.voiceSettings === "object") {
                    if (typeof s.voiceSettings.minRate === "number") min = s.voiceSettings.minRate;
                    if (typeof s.voiceSettings.maxRate === "number") max = s.voiceSettings.maxRate;
                }
                rate = Math.max(0, Math.min(1, rate));
                voiceOverWpm = Math.round(min + rate * (max - min));
                break;
            }
        } catch (e) {}
    }
    var wpm = 0;
    try {
        var t = ObjC.unwrap($.NSString.stringWithContentsOfFileEncodingError(rateFile, $.NSUTF8StringEncoding, null));
        var n = parseInt(String(t || "").trim(), 10);
        if (n > 0) wpm = Math.max(50, Math.min(1200, n));
    } catch (e) {}
    if (!wpm) wpm = voiceOverWpm;
    var synth = voiceId ? $.NSSpeechSynthesizer.alloc.initWithVoice(voiceId) : null;
    if (!synth || synth.isNil()) synth = $.NSSpeechSynthesizer.alloc.init;
    if (!synth || synth.isNil()) throw new Error("no synthesizer");
    if (wpm > 0) synth.rate = wpm;
    if (!synth.startSpeakingString(text)) throw new Error("didn't speak");
    var until = $.NSDate.dateWithTimeIntervalSinceNow(60);
    delay(0.05);
    while (synth.isSpeaking && $.NSDate.date.compare(until) < 0) {
        $.NSRunLoop.currentRunLoop.runUntilDate($.NSDate.dateWithTimeIntervalSinceNow(0.1));
    }
    return "";
}
JS
}

# say TEXT: speaks it and returns when it's done (callers that shouldn't wait add &)
say() {
    local text="$*"
    [ -n "$text" ] || return 0
    if ! speaker_js | /usr/bin/osascript -l JavaScript - "$text" "${ACC:-/Applications/Hearthstone/Accessibility}/macos-voice-rate.txt" >/dev/null 2>&1; then
        /usr/bin/say "$text"
    fi
}
