"""Fit BaiSu's planar skeleton and vector corrective skins. Run from repository root.
Requires OpenCV and NumPy only for authoring. No image files are used at runtime.
"""
import base64, json, math, struct, zlib
from pathlib import Path
import numpy as np
import cv2 as cv

src = Path('assets/default')
dst = Path('assets/baishu-rig')
config = json.loads((src/'modes.jsonc').read_text(encoding='utf-8-sig'))
paths = sorted(src.glob('*/*.png'))
# Measured landmarks in the 1000-unit design canvas. Paired eye centres set
# head roll even when a hand, fish or a blink obscures the dark components.
eyes = {
    0:(205,637,365,559), 2:(467,631,623,628), 3:(466,624,625,625),
    10:(701,902,853,900),11:(701,907,851,907),12:(712,921,867,904),
    13:(671,864,824,828),14:(649,832,800,788),15:(498,277,656,265),
    16:(703,891,855,894),21:(472,598,636,574),22:(435,582,599,587),
    23:(432,574,596,588),26:(551,807,732,802),27:(571,808,728,808),
    28:(470,853,627,840),39:(568,762,731,739),40:(518,744,682,749),
    41:(509,736,673,750),43:(563,787,742,802),44:(596,775,755,794),
    45:(553,825,729,800),46:(553,825,729,800),47:(562,792,743,796),
    48:(355,282,515,282),49:(355,282,515,282),50:(343,266,503,278),
    51:(365,291,526,283),52:(343,266,503,278),53:(386,302,545,281),
    54:(460,606,625,599),55:(474,604,635,620),56:(511,740,667,750),
    57:(516,729,669,755),58:(458,744,614,721),59:(449,738,605,715),
    60:(482,740,638,737),62:(627,388,494,358),63:(679,512,616,372),
    64:(584,643,681,507),65:(346,567,487,628),66:(335,483,401,613),
    67:(431,349,357,486),73:(381,622,532,621),74:(689,775,845,777),
    75:(687,782,854,782),76:(687,782,854,782),77:(703,891,855,894),
    78:(703,891,855,894),82:(696,569,843,542)
}
# Tail controls from base through the bend to the visible end.
tails = {
    0:[(534,403),(637,333),(721,199),(734,95)],
    15:[(493,457),(544,536),(674,600),(810,652)],
    48:[(485,491),(474,627),(446,739),(378,812)],
    49:[(485,491),(478,630),(466,738),(422,826)],
    50:[(472,487),(432,599),(365,695),(272,742)],
    51:[(485,482),(542,583),(585,697),(589,807)],
    52:[(470,484),(402,566),(307,619),(181,660)],
    53:[(502,494),(598,582),(694,640),(796,682)],
    74:[(382,738),(308,799),(193,861),(99,900)],
    75:[(385,725),(270,697),(164,622),(99,547)],
    76:[(385,725),(270,697),(164,622),(99,547)],
    82:[(392,565),(295,560),(181,548),(75,502)]
}
# Local-to-parent transforms store translation and angle in degrees.
names=['躯干','头','左耳','右耳','左眼','右眼','左前爪','右前爪','左后爪','右后爪','尾根','尾中','尾梢','尾尖','道具','特效']
parents=[-1,0,1,1,1,1,0,0,0,0,0,10,11,12,0,0]
def rotation(a):
    c,s=math.cos(a),math.sin(a)
    return np.array([[c,-s],[s,c]])

def fit(i,alpha):
    pair=eyes.get(i,(468,628,622,628))
    probe=25<=i<=47
    if i in (17,18,19,20,24): pair=(470,593,633,570)
    if i in (35,36,37,38,42): pair=(552,757,716,735)
    elif probe and i not in eyes: pair=(570,807,720,806)
    if 79<=i<=81: pair=(689,771,859,766)
    x,y,u,v=pair
    a=math.atan2(v-y,u-x)
    center=np.array([(x+u)/2,(y+v)/2])
    head=center+rotation(a)@[0,-32]
    body=(502,846)
    paws=[(455,897),(585,890),(344,921),(650,924)]
    tail=[(566,918),(485,940),(386,942),(315,921)]
    if probe:
        body=(456,807)
        paws=[(615,932),(773,932),(373,866),(462,858)]
        tail=[]
    if i==0:
        body=(523,444)
        paws=[(353,713),(477,679),(620,418),(698,397)]
    if 10<=i<=14 or i in (16,77,78):
        body=(512,811)
        paws=[(659,954),(822,954),(414,933),(524,935)]
        tail=[(370,730),(280,767),(180,778),(83,778)] if i<=14 else [(402,824),(298,878),(193,917),(88,938)]
    if 48<=i<=53 or i==15:
        body=(int(head[0])+20,435)
        bx=body[0]
        paws=[(bx-42,467),(bx+72,452),(bx-117,481),(bx+137,439)]
    if 62<=i<=67:
        body=1000-head
        paws=[body+rotation(a)@p for p in [(-80,65),(80,65),(-115,-35),(115,-35)]]
        tail=[np.array([500,500])+rotation(a)@p for p in [(160,-225),(255,-100),(265,45),(187,178)]]
    if 74<=i<=76 or 79<=i<=82:
        body=(508,588 if i==82 else 777)
        floor=[977,914,914,0,0,960,963,971,735][i-74]
        stride={79:38,80:0,81:-37}.get(i,0)
        paws=[(628-stride,floor),(760+stride,floor-6),(383+stride,floor),(498-stride,floor)]
        tail=[(359,724),(273,751),(160,767),(91,756)]
    tail=tails.get(i,tail)
    prop={17:(856,391),18:(671,523),35:(858,390),36:(699,656),61:(492,500),
          13:(784,932),14:(746,910),43:(724,653),44:(762,623),45:(622,665),
          46:(571,644),47:(657,645),56:(665,562),57:(689,578),58:(522,574),
          59:(446,572),60:(535,559)}.get(i,body)
    fx=(500,500)
    if i==61 or i>=83:
        body=fx
        tail=[]
    # Track the upper silhouette around each expected ear tip, rejecting
    # isolated translucent pixels and props outside the ear search window.
    ears=[]
    for sign in [-1,1]:
        target=head+rotation(a)@[122*sign,-178]
        xx,yy=np.rint(target).astype(int)
        l,t=max(0,xx-53),max(0,yy-51)
        ys,xs=np.where(alpha[t:yy+75,l:xx+54]>145)
        if len(xs)>20 and i not in (0,61) and not 62<=i<=67:
            target=np.array([l+np.median(xs[ys<ys.min()+8]),t+ys.min()])
        ears.append(target+rotation(a)@[0,43])
    joints=np.array([body,head,*ears,(x,y),(u,v),*paws,*(tail or [body]*4),prop,fx],float)
    angles=np.zeros(len(names))
    angles[1:6]=a
    if tail:
        angles[10:13]=[math.atan2(dy,dx) for dx,dy in np.diff(tail,axis=0)]
        angles[13]=angles[12]
    if i>=83: angles[15]=math.radians((i-83)*60)
    if i==61: angles[14]=math.radians(42)
    local={}
    for j,p in enumerate(parents):
        pos=rotation(-angles[p])@(joints[j]-joints[p]) if p>=0 else joints[j]
        local[names[j]]=[round(float(n),3) for n in (*pos,math.degrees(angles[j]-(angles[p] if p>=0 else 0)))]
    radius=np.array([145,161,51,51,52,52,54,54,52,52,68,68,68,66,75,160],float)
    if not tail: radius[10:14]=0
    if prop is body: radius[14]=0
    radius[15]=0
    if i==61 or i>=83:
        radius[:]=0
        radius[14 if i==61 else 15]=300
    return local,joints,angles,radius
# Each vertex carries two frame-local offsets and a normalized blend weight.
# Keep corrective outlines for topology changes such as a blink or puffed fur.
def fit_skin(i,image,points,angles,radii):
    g=cv.cvtColor(image,cv.COLOR_BGRA2GRAY)
    opaque=image[:,:,3]>=125
    layers=[(0xffffff,opaque)]
    if i==0:
        brown=(image[:,:,2].astype(float)-image[:,:,0])>20
        for c,b in [(0xd9c4af,226),(0xab9682,174),(0x7f6852,126),(0x60452a,88)]:
            layers.append((c,opaque&brown&(g<b)))
    if 4<=i<=9 or 29<=i<=34:
        for c,b in [(0xc1c1c1,216),(0x888888,165),(0x464646,100)]:
            layers.append((c,opaque&(g<b)))
    ink=opaque&(g<132)
    if i==0: ink&=~brown
    if 4<=i<=9 or 29<=i<=34: ink&=g<52
    if i<83: layers.append((0x2e3642,ink))
    layers.append((0x4d4d4d if i>=83 else 0,ink if i>=83 else opaque&(g<27)))
    block=bytearray()
    for color,mask in layers:
        contours,_=cv.findContours(mask.astype('uint8'),cv.RETR_LIST,cv.CHAIN_APPROX_SIMPLE)
        paths=[]
        for c in contours:
            if abs(cv.contourArea(c))<9: continue
            verts=cv.approxPolyDP(c,1.05,True).reshape(-1,2)+0.5
            if len(verts)>=3: paths.append(verts)
        if not paths: continue
        verts=np.vstack(paths)
        d=np.sum((verts[:,None,:]-points)**2,axis=2)
        score=np.exp(-d/(np.maximum(radii,1)**2))
        score[:,radii==0]=0
        score[:,[0,1]]*=[.72,.96]
        score[:,2:4]*=2
        score[:,6:14]*=1.48
        score[:,14]*=2.5
        # Keep rings/pupils rigidly attached to one eye, including closed lids.
        offset=0
        for path in paths:
            mid=(path.min(axis=0)+path.max(axis=0))/2
            eye=np.argmin(np.linalg.norm(points[4:6]-mid,axis=1))+4
            if radii[eye] and np.linalg.norm(mid-points[eye])<36 and np.ptp(path,axis=0).max()<181:
                score[offset:offset+len(path),eye]=1e6
            offset+=len(path)
        ids=np.argsort(-score,axis=1)[:,:2]
        weights=np.take_along_axis(score,ids,axis=1)**2
        mix=np.rint(weights[:,1]/weights.sum(axis=1)*255)
        delta=verts[:,None,:]-points[ids]
        co,si=np.cos(angles[ids]),np.sin(angles[ids])
        xy=np.stack([delta[:,:,0]*co+delta[:,:,1]*si,delta[:,:,1]*co-delta[:,:,0]*si],axis=2)
        xy=np.rint(xy.reshape(-1,4)*8).astype('<i2')
        raw=np.column_stack([ids,mix,xy.view('u1')]).astype('u1')
        block.extend(struct.pack('<IH',color,len(paths)))
        offset=0
        for path in paths:
            n=len(path)
            block.extend(struct.pack('<H',n))
            block.extend(raw[offset:offset+n].tobytes())
            offset+=n
    return base64.b64encode(zlib.compress(block,9)).decode()

def main():
    assert len(paths)==95 and paths[79].parent.name=='走路'
    clips=config['modes']
    poses={}
    keys={}
    used={f['res'] for m in clips.values() for f in m.get('frames',[])}
    for i,path in enumerate(paths):
        res=path.relative_to(src).as_posix()
        if res not in used: continue
        image=cv.imdecode(np.fromfile(path,dtype='u1'),cv.IMREAD_UNCHANGED)
        assert image.shape==(1000,1000,4)
        local,points,angles,radii=fit(i,image[:,:,3])
        key='idle' if i==1 else path.parent.name+'·'+str(sum(p.parent==path.parent for p in paths[:i+1]))
        keys[res]=key
        poses[key]={'joints':local,'visible':[int(j) for j in np.flatnonzero(radii)],
                    'skin':fit_skin(i,image,points,angles,radii)}
    rig={'format':'cakepet.skeletal/1','renderer':'baisu/1','joints':poses['idle']['joints'],
         'bones':[{'from':names[p],'to':names[j],'radius':1} for j,p in enumerate(parents) if p>=0],
         'poses':poses}
    config.update(id='baisu-rig',name='白酥-骨骼',note='白酥的骨骼版。在「形象」中调整所有动作共用的身体比例。',
                  resourceOrder={},appearance={'model':'baisu/1'})
    examples={'骨骼待机':'静坐','骨骼趴卧':'趴着','骨骼吸附探头':'探头','骨骼提起':'轻晃提起',
              '骨骼行走':'走路','骨骼坐下':'静坐','骨骼小跳':'跳起'}
    for name,m in clips.items():
        if name in examples:
            frames=clips[examples[name]]['frames']
            for j,k in enumerate(m['keyframes']):
                ref=frames[j%len(frames)]
                if name=='骨骼小跳' and j!=1: ref=clips['静坐']['frames'][0]
                k['pose']=keys[ref['res']]
        else:
            m['keyframes']=[dict({k:v for k,v in f.items() if k!='res'},pose=keys[f['res']]) for f in m['frames']]
        m['type']='skeletal'
        m['rig']='skeletal/baisu.cp3d.json'
    for m in clips.values(): m.pop('frames',None)
    (dst/'skeletal').mkdir(parents=True,exist_ok=True)
    (dst/'modes.jsonc').write_text(json.dumps(config,ensure_ascii=False,indent=2)+'\n',encoding='utf8')
    (dst/'skeletal/baisu.cp3d.json').write_text(json.dumps(rig,ensure_ascii=False,indent=1)+'\n',encoding='utf8')
    print(len(poses),'poses',len(clips),'motions')

if __name__=='__main__':
    main()
