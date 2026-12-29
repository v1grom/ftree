#!/usr/bin/env python3
"""Собирает brand/Kindred-Load.anicraft из тех же координат, что и знак.

Сцены: 01 Появление (60 кадров), 02 Ожидание (120), 03 Завершение (36),
512 x 512, 50 кадров в секунду. Нужен установленный AniCraft CLI:
ANICRAFT_CLI или anicraft-cli в PATH (по умолчанию — установка ArtCraft).
Запуск: python brand/tools/make-anicraft.py
"""
import json, math, subprocess, os, sys, shutil, tempfile
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
T = Path(tempfile.mkdtemp(prefix="kindred-anicraft-"))
AC = (os.environ.get("ANICRAFT_CLI") or shutil.which("anicraft-cli")
      or r"C:\Program Files\ArtCraft\AniCraft\anicraft-cli.exe")
W = 512

def clamp(x,a=0.0,b=1.0): return max(a,min(b,x))
def smooth(x): x=clamp(x); return x*x*(3-2*x)
def smoother(x): x=clamp(x); return x*x*x*(x*(6*x-15)+10)
def ease_out_cubic(x): x=clamp(x); return 1-(1-x)**3

def clip_poly(poly, inside, intersect):
    out=[]
    for i in range(len(poly)):
        a=poly[i-1]; b=poly[i]; ia=inside(a); ib=inside(b)
        if ib:
            if not ia: out.append(intersect(a,b))
            out.append(b)
        elif ia: out.append(intersect(a,b))
    return out

def clip_box(poly, xmin=32, ymin=32, xmax=480, ymax=480):
    def ix(x): return lambda a,b:(x, a[1]+(b[1]-a[1])*(x-a[0])/(b[0]-a[0]))
    def iy(y): return lambda a,b:(a[0]+(b[0]-a[0])*(y-a[1])/(b[1]-a[1]), y)
    p=clip_poly(poly, lambda q:q[0]>=xmin, ix(xmin))
    p=clip_poly(p, lambda q:q[0]<=xmax, ix(xmax))
    p=clip_poly(p, lambda q:q[1]>=ymin, iy(ymin))
    p=clip_poly(p, lambda q:q[1]<=ymax, iy(ymax))
    return p

ARM_BOX=(32.0,32.0,480.0,480.0)
def arm_full(sign):
    C=(192.0,256.0); ux,uy=4/5, sign*(-3/5); nx,ny=-uy,ux; hw=52.0
    p=[(C[0]+nx*hw, C[1]+ny*hw), (C[0]+ux*1000+nx*hw, C[1]+uy*1000+ny*hw),
       (C[0]+ux*1000-nx*hw, C[1]+uy*1000-ny*hw), (C[0]-nx*hw, C[1]-ny*hw)]
    return clip_box(p,*ARM_BOX), C, (ux,uy), 360.0

def arm_part(sign, p):
    poly,C,(ux,uy),Lmax=arm_full(sign)
    if p<=0: return []
    if p>=1: return poly
    cut=Lmax*p
    def inside(q): return (q[0]-C[0])*ux + (q[1]-C[1])*uy <= cut + 1e-9
    def inter(a,b):
        da=(a[0]-C[0])*ux+(a[1]-C[1])*uy-cut
        db=(b[0]-C[0])*ux+(b[1]-C[1])*uy-cut
        t=da/(da-db)
        return (a[0]+(b[0]-a[0])*t, a[1]+(b[1]-a[1])*t)
    poly2=clip_poly(poly, inside, inter)
    out=[]
    for q in poly2:
        if not out or (abs(q[0]-out[-1][0])>1e-4 or abs(q[1]-out[-1][1])>1e-4): out.append(q)
    if len(out)>1 and abs(out[0][0]-out[-1][0])<1e-4 and abs(out[0][1]-out[-1][1])<1e-4: out.pop()
    return out if len(out)>=3 else []

def path_from_points(pts):
    if not pts: return None
    return "M"+"L".join(f"{x:.3f} {y:.3f}" for x,y in pts)+"Z"

MARK_GRID=[(2,30),(2,2),(8,2),(8,12),(11.917,12),(25.25,2),(30,2),(30,6.562),(17.417,16),(30,25.438),(30,30),(25.25,30),(11.917,20),(8,20),(8,30)]
MARK=path_from_points([(x*16,y*16) for x,y in MARK_GRID])
PINK="#E90765"; BG="#F6F6F4"

def rect_path(x,y,w,h):
    return f"M{x:.3f} {y:.3f}H{x+w:.3f}V{y+h:.3f}H{x:.3f}Z"
def square_path(cx,cy,s):
    return rect_path(cx-s/2, cy-s/2, s, s)
def hexalpha(alpha):
    a=int(round(clamp(alpha)*255))
    return BG if a>=255 else f"{BG}{a:02x}"

# ---- parts for Enter ----
def enter_stem(f):
    p=smoother(clamp(f/34.0))
    if p<=0.002: return []
    h=448.0*p
    return [{"d":rect_path(32,480-h,96,h),"fill":PINK}]
def enter_hub(f):
    hp=clamp((f-22)/18.0)
    if hp<=0.002: return []
    s=128.0*ease_out_cubic(hp)
    return [{"d":rect_path(192-s/2,256-s/2,s,s),"fill":PINK}]
def enter_top(f):
    bp=smoother(clamp((f-30)/29.0))
    if bp<=0.002: return []
    pts=arm_part(1,bp)
    return [{"d":path_from_points(pts),"fill":PINK}] if pts else []
def enter_bottom(f):
    bp=smoother(clamp((f-30)/29.0))
    if bp<=0.002: return []
    pts=arm_part(-1,bp)
    return [{"d":path_from_points(pts),"fill":PINK}] if pts else []

# ---- Wait ----
def pulse_square(cx,cy,alpha=1.0):
    return {"d":square_path(cx,cy,48.0),"fill":hexalpha(alpha)}
def wait_mark(f): return [{"d":MARK,"fill":PINK}]
def wait_pulse(f):
    pulse=[]
    if f < 20:
        y=548+(256-548)*smooth(f/20.0)
        pulse=[pulse_square(80,y)]
    elif f < 34:
        x=80+112*smooth(clamp((f-20)/8.0))
        pulse=[pulse_square(x,256)]
    elif f <= 78:
        p=smooth(clamp((f-34)/38.0))
        D=220.0*p
        alpha=1.0 if f<=64 else clamp(1-(f-64)/14.0)
        if alpha>0.004:
            for sign in (1,-1):
                cx=192+D*0.8; cy=256+sign*(-0.6)*D
                pulse.append(pulse_square(cx,cy,alpha))
    return pulse

# ---- Ready ----
def ready_mark(f): return [{"d":MARK,"fill":PINK}]
def ready_pulse(f):
    pulse=[]
    if f < 8:
        y=536+(256-536)*smooth(f/8.0)
        pulse=[pulse_square(80,y)]
    elif f < 15:
        x=80+112*smooth(clamp((f-8)/4.0))
        pulse=[pulse_square(x,256)]
    elif f <= 30:
        p=smooth(clamp((f-15)/14.0))
        D=220.0*p
        alpha=1.0 if f<=22 else clamp(1-(f-22)/8.0)
        if alpha>0.004:
            for sign in (1,-1):
                cx=192+D*0.8; cy=256+sign*(-0.6)*D
                pulse.append(pulse_square(cx,cy,alpha))
    return pulse

def run(doc, cmds, out=None):
    script=T/"ac-script.json"
    json.dump(cmds,open(script,"w",encoding="utf-8"),ensure_ascii=False)
    args=[AC,"run",str(doc),str(script)]
    if out:
        if out.exists(): out.unlink()
        args+=["--save",str(out)]
    r=subprocess.run(args,capture_output=True,text=True,encoding="utf-8")
    if r.returncode!=0:
        print("ERR",r.stdout[-800:],r.stderr[-1600:]); raise SystemExit(1)
    return r.stdout

def load_doc(path): return json.load(open(path,encoding="utf-8"))
def scene_layers(path, scene_idx):
    d=load_doc(path)
    return [(l["id"],l["name"]) for l in d["document"]["scenes"][scene_idx]["timeline"]["layers"]]

def add_scene(doc_in, doc_out, scene_idx, name, total_frames, layer_specs):
    prev=load_doc(doc_in)
    scenes_prev=prev["document"]["scenes"]
    if scene_idx==0:
        cmds=[{"cmd":"doc.set_stage","params":{"width":W,"height":W,"fps":50,"background":BG}},
              {"cmd":"scene.rename","params":{"name":name,"scene":0}},
              {"cmd":"timeline.goto","params":{"frame":0}},
              {"cmd":"layer.rename","params":{"name":layer_specs[0][0]}}]
    else:
        cmds=[{"cmd":"scene.select","params":{"scene":len(scenes_prev)-1}},
              {"cmd":"scene.new","params":{"name":name}},
              {"cmd":"timeline.goto","params":{"frame":0}},
              {"cmd":"layer.rename","params":{"name":layer_specs[0][0]}}]
    for item in layer_specs[0][1](0): pp=dict(item); pp.setdefault("stroke",None); cmds.append({"cmd":"draw.path","params":pp})
    for lname,fn in layer_specs[1:]:
        cmds.append({"cmd":"layer.new","params":{"name":lname}})
        cmds.append({"cmd":"timeline.goto","params":{"frame":0}})
        for item in fn(0): pp=dict(item); pp.setdefault("stroke",None); cmds.append({"cmd":"draw.path","params":pp})
    cmds.append({"cmd":"timeline.insert_frame","params":{"all_layers":True,"frame":1,"count":total_frames-1}})
    if doc_out.exists(): doc_out.unlink()
    run(doc_in,cmds,doc_out)
    doc_after=load_doc(doc_out)
    names=[s["name"] for s in doc_after["document"]["scenes"]]
    actual=names.index(name)
    layers=scene_layers(doc_out,actual)
    print("scene",actual,name,"names",names,"layers",layers)
    cmds=[{"cmd":"scene.select","params":{"scene":actual}}]
    for lname,fn in layer_specs:
        lid=next(i for i,n in layers if n==lname)
        cmds.append({"cmd":"layer.select","params":{"layer":lid}})
        for f in range(total_frames-1,0,-1):
            cmds.append({"cmd":"timeline.goto","params":{"frame":f}})
            cmds.append({"cmd":"timeline.insert_blank_keyframe","params":{"frame":f}})
            for item in fn(f):
                pp=dict(item); pp.setdefault("stroke",None); cmds.append({"cmd":"draw.path","params":pp})
    tmp=T/f"ac-s{actual}.anicraft"
    if tmp.exists(): tmp.unlink()
    print("  commands:",len(cmds))
    run(doc_out,cmds,tmp)
    return tmp

if __name__=="__main__":
    start=T/"ac-start.anicraft"
    if start.exists(): start.unlink()
    r=subprocess.run([AC,"new","--out",str(start),"--width",str(W),"--height",str(W),"--fps","50"],capture_output=True,text=True,encoding="utf-8")
    if r.returncode: print(r.stderr); raise SystemExit(1)
    d1=add_scene(start, T/"ac-build1.anicraft", 0, "01 Появление", 60, [
        ("Ствол", enter_stem), ("Узел", enter_hub), ("Верхняя ветвь", enter_top), ("Нижняя ветвь", enter_bottom)])
    d2=add_scene(d1, T/"ac-build2.anicraft", 1, "02 Ожидание", 120, [
        ("Знак", wait_mark), ("Импульс", wait_pulse)])
    d3=add_scene(d2, T/"ac-build3.anicraft", 2, "03 Завершение", 36, [
        ("Знак", ready_mark), ("Импульс", ready_pulse)])
    final=REPO/"brand"/"Kindred-Load.anicraft"
    shutil.copyfile(d3, final)
    shutil.rmtree(T, ignore_errors=True)
    info=json.loads(subprocess.run([AC,"info",str(final)],capture_output=True,text=True,encoding="utf-8").stdout)
    print("FINAL movie_frames",info["movie_frames"],"scenes",[(s.get("name"),s.get("frames")) for s in info.get("scenes",[])])

