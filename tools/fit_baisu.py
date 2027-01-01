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
    raised=group=="提起"
    moving=group in ("走路","落地","跳起","蠕动","扒鱼") and not raised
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
    front=[(459,867),(599,865)]
    rear=[(348,927),(660,927)]
    tail_start=(354,858)
    tail=[108,42,9,1,-5,-6]
    tail_front=1
    # The seated lower body survives changes to gaze, expression and props.
    seated=not (probe or moving or raised or spin or group=="支鱼")
    if seated:
        tail_start=(343,852)
        tail=[110,29,3,0,-4,-2]
        # Place both forepaws one sole depth above the seated haunch baseline.
        wrist_y=hip[1]+133-29
        front=[(476,wrist_y),(568,wrist_y)]
    if probe:
        peek=1
        root=(500,914,0)  # centre, 86 units above the canvas bottom
        hip=(438,815);chest=(570,812);head=(645,771)
        rear=[(366,887),(488,883)]
        front=[(558,944),(736,939)]
        tail_start=(397,811);tail=[-120,-49,4,52,135,200];tail_front=0
        if group=="探头":
            blink=[0,1,.64,1][n-1]
            if n==4: head=(560,803);squash=.77;tilt=-6
    if group=="安静":
        blink=[0,.36,1][n-1];anger=blink
        # Lift the arc across the lap from its base. The final links follow the bend.
        tail=[111,24,-4,-12,-15,-10] if n==2 else [112,19,-10,-24,-26,-16]
        head=(545,596+3*(n-1)); tilt=-.8*(n-1); ear=1.4*(n-1)
    if group.startswith("炸毛"):
        fluff=1
        ear=2+n;head=(545,591-5*n)
        tail=[v+(n-1)*w for v,w in zip(tail,[0,-1,-4,-10,-15,-14])]
        if n==2:tail=[110,46,5,-4,-17,-21]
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
        tilt=0;head=(529 if n==1 else 552,614);progress=n-1
        blink=1;effect="shake";ear=9
    if eat:
        tilt=-9;gaze=1;yaw=.52;mouth=.9 if "吸引" in group or n in (1,2) else .1
        head=(head[0]-6,head[1]-16+10*(n==3))
        if "吸引" not in group and n<=2:effect="feed";progress=n-1
    if happy:
        tilt=[-10,5,9][n-5];blink=1;head=(head[0]+tilt*2,head[1]-31)
        effect="joy";progress=(n-5)*.5;ear=3*tilt/4
    if happy and not probe:
        # The seated turn follows the three feed_fish poses. Rotate the
        # muzzle across the skull while the chin stays over the shoulders.
        dx,dy,tilt,turn,eye_y=[(8,-191,-12,43,25),(15,-205,2,-8,14),(20,-186,11,-42,25)][n-5]
        head=(chest[0]+dx,chest[1]+dy)
        yaw=round(turn/50,2)
    if probe:
        # Rotate about the resting chin. Most compression goes into the
        # crown and the pressed ear, with only a small load on the chest.
        if pat:
            tilt=[6,8,-6,-8,2][n-1]
            squash=[.94,.92,.95,.93,.97][n-1]
            angle=radians(tilt)
            radius=148*squash
            head=(645+radius*sin(angle),919-radius*cos(angle))
            ear=0
        elif eat:
            head=(639,770 if n<3 else 776)
        elif happy:
            head=(645+tilt,763)
        chest=(570+.52*(head[0]-645),812+(.35 if pat else .55)*(head[1]-771))
    if moving:
        side=1;yaw=.86
        tail_front=0
        stride=0
        bob=0
        floor=929
        hip=(456,789+bob);chest=(639,793+bob);head=(745,736+bob)
        tail_start=(404,699+bob)
        tail=[149,146,157,174,186,195]
        if group in ("蠕动","扒鱼"):
            flat=1;yaw=.65
            crouch=n==2 or (group=="扒鱼" and n in (3,4,5))
            hip=(465,858-31*crouch);chest=(612,856);head=(752,851)
            tail_start=(400,771);tail=[138,140,144,152,166,183] if not crouch else [144,145,148,155,174,192]
            squash=.91
            if group=="扒鱼" and n<6:
                tension=[0,.06,.2,.56,1][n-1]
                tail_start=(399-19*tension,740+12*tension)
                tail=[184,166,173,181-12*tension,186-15*tension,180-19*tension]
                effect="pull";hip=(470-22*tension,766+18*tension)
                chest=(612-30*tension,855-64*tension)
                head=(756-55*tension,851-94*tension)
                blink=min(1,(n-1)*.6);tilt=-(n-1)*3
                if n>=3:effect="catch";mouth=.45;progress=(n-3)/2
        if group=="蠕动":
            # Compressed rest and elongated glide. The paws trail passively.
            tucked=n==1
            hip=(466,844) if tucked else (438,873)
            chest=(620,858);head=(768,856)
            tail_start=(380,777) if tucked else (382,815)
            tail=[140,142,145,149,161,171] if tucked else [153,155,157,159,161,170]
        if group=="落地":
            reach=.3
            floor=[929,890,929][n-1]
            squash=[.93,.79,.82][n-1]
            blink=1
            head=(757,floor-199);hip=(462,floor-139);chest=(621,floor-146)
            tail_start=(372,floor-193)
            tail=[[154,151,158,167,170,177],[196,212,215,220,226,231],[183,197,199,205,210,214]][n-1]
        if group=="跳起":
            reach=1
            floor=731;hip=(472,611);chest=(645,583);head=(735,517);tilt=-9
            tail_start=(399,581);tail=[178,181,186,194,204,214];stride=41
        front=[(650-stride,floor),(776+stride,floor-6)]
        rear=[(405+stride,floor),(488-stride,floor-5)]
        if flat:rear=[(358,955),(458,950)];front=[(570,953),(737,947)]
        if group=="蠕动":
            front=[(507,963),(572,960)]
            rear=[(324,966),(394,963)] if tucked else [(304,967),(367,964)]
        if group=="扒鱼" and n<6:
            front=[(597-11*tension,949),(719-23*tension,945)]
            rear=[(363-15*tension,949),(461-8*tension,948)]
        if reach==1:rear=[(363,752),(422,733)];front=[(741,652),(808,633)]
    if group=="走路":
        # Neutral contacts. Phase, lift and bob are evaluated at runtime.
        hip=(454,789);chest=(639,793);head=(745,736);tilt=-1
        rear=[(399,955),(500,959)];front=[(651,955),(770,959)]
        tail_start=(424,705);tail=[150,155,162,175,182,187]
    if group=="扒鱼" and n==6:
        # Recoil is a backward spring with the hind leg kicked out.
        effect="recoil";flat=side=0;hang=1;yaw=.48;tail_front=0;root=(500,365,-10)
        hip=(557,457);chest=(532,365);head=(491,223);tilt=5;squash=1
        front=[(499,385),(606,373)];rear=[(551,470),(724,424)]
        tail_start=(524,518);tail=[73,60,52,39,26,14]
    if raised:
        hang=1;yaw=-.4
        k=n-1
        swing=[-4,5,-21,19,-41,43][k]
        tail_front=0
        # Keep the grab point steady. The tucked foot and the kicking foot
        # follow different arcs; a reflected whole-body tilt cannot do this.
        root=(446,249,0)
        head=(446,249+abs(swing)*.23);tilt=-swing*.17
        hip=[(474,423),(480,423),(435,419),(521,436),(394,401),(562,414)][k]
        chest=[(452,356),(454,356),(427,350),(478,361),(403,337),(504,356)][k]
        front=[[(375,394),(465,397)],[(377,394),(468,396)],
               [(340,380),(430,400)],[(412,406),(510,394)],
               [(310,360),(405,388)],[(436,409),(536,390)]][k]
        tail_start=[(479,510),(488,510),(441,505),(515,515),(417,488),(543,502)][k]
        # Curvature travels from the root to the tip as the pet swings.
        tail=[
            [90,95,102,109,119,130],[84,89,96,104,111,119],
            [94,108,121,132,147,161],[62,61,68,83,96,104],
            [102,116,128,138,151,162],[83,75,68,60,48,31]][k]
        rear=[[(315,467),(519,478)],[(317,466),(524,478)],
              [(246,407),(460,479)],[(352,499),(558,490)],
              [(205,386),(414,460)],[(391,520),(584,487)]][k]
    if spin:
        root=(500,500,phase-60);yaw=-.74+.09*sin(radians(phase))
        # Phase 0 is the first reference: head tucked left, rump below.
        hip=(384,696);chest=(690,524);head=(612,351);tilt=-26
        hip=(hip[0],hip[1]+5*sin(radians(phase)))
        head=(head[0]+7*sin(radians(phase)),head[1]+5*cos(radians(phase)))
        front=[(594,503),(719,455)];rear=[(315,541),(456,633)]
        tail_start=(183,572);tail=[-97,-81,-64,-48,-34,-22];tail[-1]+=7*sin(radians(phase));tail_front=0
        spin_eye=1;effect="wind" if group=="风滚草" else "roll"
        progress=(n-1)/6
    if group=="支鱼": effect="food"
    if effect in ("wind","food"):
        return dict(scene=True,layers=[dict(kind=effect,mount="场景",phase=round(progress,3))])
    layers=[]
    if effect:
        mount={"pull":"重心","recoil":"重心","wait":"左耳","pat":"头顶","feed":"嘴巴","catch":"嘴巴","joy":"头","shake":"头","roll":"重心"}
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
    if group=="蠕动":spine=(524,801) if tucked else (507,838)
    put((spine[0],spine[1]-13))
    put(chest);put(between(chest,head,.43));put(head,tilt)
    if happy and not probe:
        for sign in (-1,1):
            far=max(0,sign*turn)
            local(sign*123+round(turn*.28),-119+round(far*.27),round(-tilt*.43-sign*3,1))
        for sign in (-1,1):
            far=max(0,sign*turn)
            local(sign*(77-round(far*.23))+turn,eye_y+round(far*.08))
        local(turn,eye_y+77)
    elif probe and pat:
        # Lower only the ear underneath the moving glove.
        left,right=[(0,1),(0,1),(1,0),(1,0),(.6,.15)][n-1]
        local(-123-15*left,-119+32*left,-43*left)
        local(123+15*right,-119+32*right,43*right)
    else:
        local(-123+7*yaw,-119-9*yaw,-ear);local(123-6*yaw,-119,ear)
    if not (happy and not probe):
        local(-77+33*yaw,32,16*anger);local(77+29*yaw,32,-16*anger);local(48*yaw,109+mouth*2)
    # Two links per limb. Solve an elbow/knee offset perpendicular to reach.
    for feet,base_point,sign in [(front,chest,1),(rear,hip,-1)]:
        for sign_x,foot in zip([-1,1],feet):
            origin=(base_point[0]+sign_x*(46 if moving else 80),base_point[1]+15)
            dx,dy=foot[0]-origin[0],foot[1]-origin[1]
            length=max(1,hypot(dx,dy))
            bend=min(45,max(13,(205-length)*.38))*sign
            put(origin)
            if group=="蠕动":
                put((origin[0]+dx*.46,foot[1]-(32 if sign>0 else 69 if tucked else 26)))
            else:put((origin[0]+dx*.5-bend*dy/length,origin[1]+dy*.5+bend*dx/length))
            # Pad orientation is local to the paw and stays editable.
            angle=0
            if raised and sign<0:angle=(62 if sign_x<0 else 83)-abs(swing)*.46
            if reach==1 and sign<0:angle=-24
            put(foot,angle)
    put(tail_start,tail[0])
    for j,a in enumerate(tail):
        length=73 if spin else 57 if seated else 61 if group=="走路" else 51 if not moving and not raised else 55
        local(length,0,tail[min(j+1,5)]-a)
    drive={}
    if group=="走路":
        # Four toe contacts on a common baseline. Offsets are in leg lengths.
        contacts=[[[-.11,0],[.17,0],[.17,0],[-.15,-.03]],
                  [[-.04,-.054],[.06,0],[-.13,-.049],[-.04,0]],
                  [[.24,0],[-.064,-.045],[-.37,0],[.13,-.035]]]
        drive=dict(drive="stride",phase=round((n-1)/3,7),contacts=sum(contacts,[]))
    elif group=="提起":drive=dict(drive="carry")
    elif seated:drive=dict(drive="rest")
    if eat and n in (3,4):drive["chew"]=1 if n==3 else -1
    return dict(joints=joints,**drive,shape=[round(float(v),3) for v in
        (blink,fluff,gaze,mouth,spin_eye,tail_front,squash,anger,side,peek,hang,flat,reach,yaw)],layers=layers)

keys=dict.fromkeys(f['pose'] for m in modes.values() for f in m.get('keyframes', []))
poses={key:motion(key) for key in keys}
# This portrait has no timeline keys. Preserve the pose used by the built-in box scene.
outing=[[500,495,0],[69,-55,0],[-78,40,0],[-91,75,0],[-61,13,0],[-57,-53,-14],
        [-120,-119,0],[122,-120,0],[-101,39,0],[68,39,0],[-16,104,0],
        [49,7,0],[-19,95,0],[-61,60,48],[-69,7,0],[-56,87,0],[-64,66,48],
        [-36,20,0],[23,37,0],[30,25,0],[42,15,0],[24,26,0],[20,18,0],
        [27,-54,-38],[60,0,-6],[62,0,-16],[60,0,-16],[62,0,-11],[62,0,7],[60,0,0]]
poses["外出·1"]=dict(joints=dict(zip(names,outing)),shape=[0,0,0,0,0,0,1,0,0,0,0,0,0,-.3],
                    layers=[dict(kind="outing",mount="场景",z=-1)])
doc={"format":"cakepet.skeletal/1","renderer":"baisu/2","skeleton":"cat/1",
     "joints":poses["idle"]["joints"],"bones":bones,"poses":poses}
(base/"skeletal/baisu.cp3d.json").write_text(json.dumps(doc,ensure_ascii=False,separators=(',',':'))+'\n',encoding="utf8")

