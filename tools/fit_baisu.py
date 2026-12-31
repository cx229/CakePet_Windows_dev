"""Author the BaiSu motion library. Run from the repository root with Python 3.
The design canvas is 1000 units square. All positions below are rig targets,
never outline vertices. The renderer builds a single adaptive surface from them.
"""
import json
from pathlib import Path
from math import atan2, cos, sin, radians, degrees, hypot

base = Path("assets/baishu-rig")
modes = json.loads((base/"modes.jsonc").read_text(encoding="utf8"))["modes"]
names = "重心 骨盆 脊柱 胸口 颈部 头 左耳 右耳 左眼 右眼 下颌 左肩 左肘 左前爪 右肩 右肘 右前爪 左髋 左膝 左后爪 右髋 右膝 右后爪 尾根 尾一 尾二 尾三 尾四 尾五 尾尖".split()
parents = [-1,0,1,2,3,4,5,5,5,5,5,3,11,12,3,14,15,1,17,18,1,20,21,1,23,24,25,26,27,28]
bones = [dict(**{"from":names[p],"to":names[j]},radius=1) for j,p in enumerate(parents) if p>=0]

def polar(length, angle):
    return [round(length*cos(radians(angle)),2),round(length*sin(radians(angle)),2)]

def motion(key):
    group,_,num=key.partition("·")
    n=int(num or 1)
    probe=group.startswith("探头")
    spin=group in ("滚动","风滚草")
    raised=group=="提起" or (group=="扒鱼" and n==6)
    moving=group in ("走路","落地","跳起","外出","蠕动","扒鱼") and not raised
    happy="投食" in group and n>=5
    eat="投食" in group and n<5
    pat="摸摸头" in group
    phase=(n-1)*60
    # Expression and secondary motion channels, always in the same order.
    blink=fluff=gaze=mouth=spin_eye=tail_front=ear=anger=0
    squash=1
    # Continuous perspective, compression and foreshortening controls.
    side=hang=peek=flat=reach=yaw=0
    effect=""; progress=0
    root=(500,802,0)
    hip=(501,851); chest=(532,766); head=(545,596)
    tilt=0
    front=[(452,929),(576,933)]
    rear=[(348,927),(660,927)]
    tail_start=(353,840)
    tail=[116,59,10,1,-4,0]
    tail_front=1
    if probe:
        peek=1
        root=(580,800,0)
        hip=(438,815);chest=(570,812);head=(645,771)
        rear=[(366,887),(488,883)]
        front=[(590,941),(765,940)]
        tail_start=(397,811);tail=[-120,-49,4,52,135,200];tail_front=0
        if group=="探头":
            blink=[0,1,.64,1][n-1]
            if n==4: head=(560,803);squash=.77;tilt=-6
    if group=="安静":
        blink=[0,.36,1][n-1];anger=blink
        tail=[v+(n-1)*w for v,w in zip(tail,[0,-2,-4,-10,-16,-14])]
        front[0]=(450-12*n,923-18*n)
    if group.startswith("炸毛"):
        fluff=1 if group=="炸毛-立毛" else .75
        ear=10+n*2;head=(545,591-5*n)
        tail=[v+(n-1)*w for v,w in zip(tail,[0,-1,-4,-10,-15,-14])]
        if group=="炸毛-立毛" and n==2:tail=[115,56,6,-9,-19,-24]
    if group in ("思考","探头宕机"):
        effect="wait";progress=(n-1)/6;ear=3*sin(radians(phase));tilt=1.5*cos(radians(phase))
    if pat:
        effect="pat";progress=[.8,1,.54,.07,.43][n-1]
        blink=1
        tilt=[9,12,-5,-9,2][n-1]
        head=(head[0]+[28,36,-12,-20,4][n-1],head[1]+[32,44,54,44,31][n-1])
        if not probe:head=(head[0],head[1]+55)
        squash=.84;ear=18
        if not probe:tail=[116,55,7,-15,-28,-27]
    if group=="摇头":
        tilt=-16 if n==1 else 16;head=(545+tilt*2,613)
        blink=1;effect="shake";ear=9
    if eat:
        tilt=-9;gaze=1;yaw=.52;mouth=.9 if "吸引" in group or n in (1,2,4) else .1
        head=(head[0]-6,head[1]-16+10*(n==3))
        if "吸引" not in group and n<=2:effect="feed";progress=n-1
    if happy:
        tilt=[-10,5,9][n-5];blink=1;head=(head[0]+tilt*2,head[1]-31)
        effect="joy";progress=(n-5)*.5;ear=3*tilt/4
    if moving:
        side=1;yaw=.86
        tail_front=0
        stride=[22,0,-24][n-1] if group=="走路" else 0
        bob=[0,-4,3][n-1] if group=="走路" else 0
        floor=929
        hip=(456,789+bob);chest=(639,793+bob);head=(745,736+bob)
        tail_start=(404,699+bob)
        tail=[150,157,165,175,184,179]
        if group=="走路":
            tail=[v+stride*j*.075 for j,v in enumerate(tail)]
            tilt=-1.8+stride*.02
        if group in ("蠕动","扒鱼"):
            flat=1;yaw=.65
            crouch=n==2 or (group=="扒鱼" and n in (3,4,5))
            hip=(465,858-31*crouch);chest=(612,856);head=(752,851)
            tail_start=(400,771);tail=[141,145,149,154,165,180] if not crouch else [164,165,172,177,180,187]
            squash=.91
            if group=="扒鱼" and n<6:
                tail_start=(401,741);tail=[186,169,177,189,180,171]
                hip=(470,766);head=(756-20*max(0,n-3),845-36*max(0,n-3))
                blink=min(1,(n-1)*.6);tilt=-(n-1)*3
                if n>=4:effect="catch";mouth=1;progress=n-4
        if group=="落地":
            reach=.3
            floor=[929,890,929][n-1]
            squash=[.93,.79,.82][n-1]
            blink=1
            head=(757,floor-199);hip=(462,floor-139);chest=(621,floor-146)
            tail_start=(372,floor-193)
            tail=[[154,151,158,167,170,177],[196,212,215,220,226,231],[183,197,199,205,210,214]][n-1]
        if group in ("跳起","外出"):
            reach=1
            floor=731;hip=(465,631);chest=(618,562);head=(735,518);tilt=-11
            tail_start=(375,579);tail=[185,191,191,196,204,218];stride=41
            if group=="外出":
                root=(500,490,150);effect="out";anger=1;blink=.32
                hip=(380,530);chest=(550,478);head=(720,500);floor=600
                tail_start=(324,475);tail=[159,140,122,107,104,99]
                tilt=-178;yaw=.14
        front=[(650-stride,floor),(776+stride,floor-6)]
        rear=[(405+stride,floor),(488-stride,floor-5)]
        if group=="走路":
            rear=[[(402,942),(491,944)],[(366,930),(485,943)],[(365,940),(516,943)]][n-1]
            front=[[(643,947),(801,944)],[(656,946),(782,945)],[(699,944),(780,937)]][n-1]
        if flat:rear=[(358,955),(458,950)];front=[(570,953),(737,947)]
        if reach==1:rear=[(357,floor),(458,floor-4)];front=[(621,floor-57),(714,floor-74)]
    if raised:
        hang=1;yaw=-.4
        k=n-1 if group=="提起" else 5
        swing=[-4,5,-21,19,-41,43][k]
        tail_front=0
        head=(446,249+abs(swing)*.23);tilt=swing*.10
        root=(446,249,-swing*.27)
        hip=(472+swing*1.6,407);chest=(460,351)
        front=[(369+swing,412),(486+swing,401)]
        rear=[(326+2*swing,476),(507+2*swing,484)]
        tail_start=(492+1.5*swing,494)
        tail=[v-swing*f+3*sin(radians(j*37+k*25)) for j,(v,f) in enumerate(zip([88,90,98,108,116,121],[.67,.87,1,1.22,1.32,1.55]))]
    if spin:
        root=(500,500,phase-60)
        hip=(400,663);chest=(653,644);head=(606,373);tilt=61
        front=[(628,566),(768,568)];rear=[(269,518),(423,575)]
        tail_start=(225,602);tail=[-100,-88,-72,-57,-40,-20];tail_front=0
        spin_eye=1;effect="wind" if group=="风滚草" else "roll"
        progress=(n-1)/6
    if group=="支鱼": effect="food"
    if effect in ("wind","food"):
        return dict(scene=True,layers=[dict(kind=effect,mount="场景",phase=round(progress,3))])
    layers=[]
    if effect=="out":
        layers=[dict(kind="box",mount="场景",z=-1),dict(kind="shards",mount="场景",z=1),
                dict(kind="caption",mount="场景",z=2)]
    elif effect:
        mount={"wait":"左耳","pat":"头顶","feed":"嘴巴","catch":"嘴巴","joy":"头","shake":"头","roll":"重心"}
        layers=[dict(kind=effect,mount=mount[effect],phase=round(progress,3))]
    joints={}
    absolute=[]
    def put(point,angle=0):
        j=len(absolute);p=parents[j]
        x,y=point
        if p>=0:
            px,py,pa=absolute[p]
            dx,dy=x-px,y-py
            c,s=cos(radians(pa)),sin(radians(pa))
            x,y=dx*c+dy*s,dy*c-dx*s
            angle-=pa
        joints[names[j]]=[round(v,2) for v in (x,y,angle)]
        absolute.append((*point,0 if j==0 else angle+(absolute[p][2] if p>=0 else 0)))
    def local(x,y,a=0):
        j=len(absolute);p=parents[j]
        joints[names[j]]=[round(v,2) for v in (x,y,a)]
        px,py,pa=absolute[p];c,s=cos(radians(pa)),sin(radians(pa))
        absolute.append((px+x*c-y*s,py+x*s+y*c,pa+a))
    def between(a,b,t=.5):
        return tuple(x*(1-t)+y*t for x,y in zip(a,b))
    put(root[:2],root[2]);put(hip)
    spine=between(hip,chest)
    put((spine[0],spine[1]-13))
    put(chest);put(between(chest,head,.43));put(head,tilt)
    local(-123+7*yaw,-119-9*yaw,-ear);local(123-6*yaw,-119,ear)
    local(-77+33*yaw,32,16*anger);local(77+29*yaw,32,-16*anger);local(30*yaw,104+mouth*19)
    # Two links per limb. Solve an elbow/knee offset perpendicular to reach.
    for feet,base_point,sign in [(front,chest,1),(rear,hip,-1)]:
        for sign_x,foot in zip([-1,1],feet):
            origin=(base_point[0]+sign_x*(46 if moving else 80),base_point[1]+15)
            dx,dy=foot[0]-origin[0],foot[1]-origin[1]
            length=max(1,hypot(dx,dy))
            bend=min(45,max(13,(205-length)*.38))*sign
            put(origin)
            put((origin[0]+dx*.5-bend*dy/length,origin[1]+dy*.5+bend*dx/length))
            put(foot)
    put(tail_start,tail[0])
    for j,a in enumerate(tail):
        local(84 if spin else (51 if not moving and not raised else 55),0,tail[min(j+1,5)]-a)
    return dict(joints=joints,shape=[round(float(v),3) for v in
        (blink,fluff,gaze,mouth,spin_eye,tail_front,squash,anger,side,peek,hang,flat,reach,yaw)],layers=layers)

keys=dict.fromkeys(f['pose'] for m in modes.values() for f in m['keyframes'])
poses={key:motion(key) for key in keys}
doc={"format":"cakepet.skeletal/1","renderer":"baisu/2","skeleton":"cat/1",
     "joints":poses["idle"]["joints"],"bones":bones,"poses":poses}
(base/"skeletal/baisu.cp3d.json").write_text(json.dumps(doc,ensure_ascii=False,separators=(',',':'))+'\n',encoding="utf8")

