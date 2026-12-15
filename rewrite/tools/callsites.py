# Lists every accessibility call build 54 added inside the game's own methods and whether the rewrite hooks that
# method (HOOKED/MISSING). Usage: python3 callsites.py <clone of the private bundle> rewrite/Mod/hooks.txt
# Prints game code excerpts locally; never share its output (decompiled game code).
import subprocess,re,sys,os,difflib,collections
D=sys.argv[1]; hooksfile=sys.argv[2]
def git(*a): return subprocess.run(["git","-C",D]+list(a),capture_output=True,text=True).stdout
files=[f for f in git("diff","--name-only","plain","37.0.2.256589-HSA","--","Assembly-CSharp").split() if f.endswith(".cs") and "/Accessibility/" not in f]
ACC=re.compile(r'Accessib|AccessibilityMgr|MacAddOns|MacSpeech|MacPhrases|HSA|LocalizationUtils|LocalizationKey|AccessibleKey|AccessibleGameplay|AccessibleSpeech|ReadPopup|ReadScreen|HandleAccessibility|UpdateAccessible|ShowUI\(|HideUI\(|OutputNotification')
hdr=re.compile(r'^(\t+)(?:\[[^\]]*\]\s*)?(?:(?:public|private|protected|internal|static|virtual|override|sealed|abstract|async|new|unsafe|extern)\s+)+[\w<>\[\],\.\s\?]+?\s(\w+)\s*\(([^)]*)\)\s*$',re.M)
def methods(src):
    out=collections.defaultdict(list)
    lines=src.split("\n")
    for i,l in enumerate(lines):
        m=hdr.match(l)
        if not m or i+1>=len(lines) or lines[i+1].strip()!="{": continue
        depth=0; body=[]
        for j in range(i+1,len(lines)):
            depth+=lines[j].count("{")-lines[j].count("}")
            body.append(lines[j])
            if depth==0: break
        out[m.group(2)].append(body)
    return out
hooks=set()
for l in open(hooksfile):
    p=l.rstrip("\n").split("\t")
    if len(p)>=4 and not l.startswith("#"):
        hooks.add((p[2].split("/")[-1].split(".")[-1],p[3]))
for f in files:
    a=git("show","plain:"+f); b=git("show","37.0.2.256589-HSA:"+f)
    if not a or not b: continue
    ma,mb=methods(a),methods(b)
    cls=os.path.basename(f)[:-3]
    newnames=[n for n in mb if n not in ma]
    NEW=re.compile(r'\b('+'|'.join(map(re.escape,newnames))+r')\s*\(') if newnames else None
    for name,bodies in mb.items():
        for k,body in enumerate(bodies):
            orig=ma.get(name,[])
            ob=orig[k] if k<len(orig) else []
            sb=[x.strip() for x in body]; so=[x.strip() for x in ob]
            ins=[]
            for tag,i1,i2,j1,j2 in difflib.SequenceMatcher(None,so,sb,autojunk=False).get_opcodes():
                if tag in("insert","replace"): ins+= [x for x in sb[j1:j2] if ACC.search(x) or (NEW and NEW.search(x) and not x.startswith('//'))]
            if not ins or not ob: continue
            hooked=(cls,name) in hooks
            print(("HOOKED  " if hooked else "MISSING ")+f"{cls}.{name}: "+" | ".join(ins)[:200])
