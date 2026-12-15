# Lists after-hooks (postfix/both) where build 54's call came before other game code in that method, so a
# postfix may run too late. Usage: python3 hook-timing.py <clone of the private bundle> rewrite/Mod/hooks.txt
# Prints hook ids and short code excerpts locally; never share its output (decompiled game code).
import subprocess,sys,re,os,difflib
D=sys.argv[1]; hooks=sys.argv[2]
def show(rev,path):
    r=subprocess.run(["git","-C",D,"show",f"{rev}:{path}"],capture_output=True,text=True)
    return r.stdout if r.returncode==0 else None
files=subprocess.run(["git","-C",D,"ls-tree","-r","--name-only","plain"],capture_output=True,text=True).stdout.split("\n")
byname={}
for f in files:
    if f.endswith(".cs"): byname.setdefault(os.path.basename(f)[:-3],[]).append(f)
def methods(src,name,nparams):
    out=[]
    for m in re.finditer(r'^[ \t]*(?:(?:public|private|protected|internal|static|virtual|override|sealed|abstract|async|new|unsafe|extern)\s+)+[\w<>\[\],\.\s\?]+?\s'+re.escape(name)+r'\s*\(([^)]*)\)\s*\n\s*\{',src,re.M):
        ps=m.group(1).strip()
        n=0 if not ps else len(re.split(r',(?![^<]*>)',ps))
        if n!=nparams: continue
        i=m.end()-1; depth=0
        for j in range(i,len(src)):
            if src[j]=='{': depth+=1
            elif src[j]=='}':
                depth-=1
                if depth==0: out.append(src[i+1:j]); break
    return out
for line in open(hooks):
    if line.startswith("#") or not line.strip(): continue
    p=line.rstrip("\n").split("\t")
    if len(p)<5: continue
    hid,kind,typ,meth,params=p[:5]
    if kind not in("postfix","both"): continue
    n=0 if params=="-" else len(re.split(r',(?![^<]*>)',params))
    outer=typ.split("/")[0].split(".")[-1]
    cands=byname.get(outer,[])
    if not cands: print(f"?? {hid}: no file for {outer}"); continue
    path=cands[0]; a=show("plain",path); b=show("37.0.2.256589-HSA",path)
    if a is None or b is None: continue
    ma=methods(a,meth,n); mb=methods(b,meth,n)
    if len(ma)!=1 or len(mb)!=1:
        print(f"?? {hid}: {len(ma)}/{len(mb)} bodies"); continue
    al=[l.strip() for l in ma[0].split("\n") if l.strip()]
    bl=[l.strip() for l in mb[0].split("\n") if l.strip()]
    if al==bl: continue
    sm=difflib.SequenceMatcher(None,al,bl,autojunk=False)
    inserts=[(i1,j1,j2) for tag,i1,i2,j1,j2 in sm.get_opcodes() if tag in("insert","replace")]
    # original statements after the first insertion (ignoring trailing return/braces)
    tail=[l for l in al[inserts[0][0]:] if l not in("}","{","return;")] if inserts else []
    if tail:
        first=bl[inserts[0][1]:inserts[0][2]]
        print(f"FLAG {hid} [{kind}] {typ}.{meth}: insert at {inserts[0][0]}/{len(al)} orig lines, {len(tail)} orig after; first insert: {' | '.join(first)[:150]}")
