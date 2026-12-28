# Generates the dial artwork as SVG pages, renders them with headless Edge, and builds a preview.
import math,subprocess,os,sys,tempfile
H=os.path.dirname(os.path.abspath(__file__)); EDGE=sys.argv[1]
DEF='''<defs>
<linearGradient id="gold" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#e6d3a0"/><stop offset=".45" stop-color="#b3935a"/><stop offset="1" stop-color="#6e5430"/></linearGradient>
<linearGradient id="silver" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#eef1f2"/><stop offset=".5" stop-color="#b4bcc4"/><stop offset="1" stop-color="#6d7884"/></linearGradient>
<linearGradient id="fadeh" x1="0" x2="1"><stop offset="0" stop-color="#fff" stop-opacity="0"/><stop offset=".22" stop-color="#fff"/><stop offset=".78" stop-color="#fff"/><stop offset="1" stop-color="#fff" stop-opacity="0"/></linearGradient>
<radialGradient id="smoke"><stop offset="0" stop-color="#050404" stop-opacity=".6"/><stop offset=".3" stop-color="#060504" stop-opacity=".48"/><stop offset=".6" stop-color="#070605" stop-opacity=".2"/><stop offset=".82" stop-color="#080706" stop-opacity=".05"/><stop offset="1" stop-color="#080706" stop-opacity="0"/></radialGradient><radialGradient id="md"><stop offset="0" stop-color="#0b1016" stop-opacity=".96"/><stop offset=".86" stop-color="#0b1016" stop-opacity=".9"/><stop offset="1" stop-color="#0b1016" stop-opacity="0"/></radialGradient>
<radialGradient id="sg"><stop offset="0" stop-color="#ffcf7a" stop-opacity=".55"/><stop offset=".5" stop-color="#e79a3c" stop-opacity=".18"/><stop offset="1" stop-color="#e79a3c" stop-opacity="0"/></radialGradient>
<radialGradient id="mg"><stop offset="0" stop-color="#c4d6ea" stop-opacity=".42"/><stop offset=".5" stop-color="#8ea9c8" stop-opacity=".14"/><stop offset="1" stop-color="#8ea9c8" stop-opacity="0"/></radialGradient>
<filter id="worn" x="-5%" y="-5%" width="110%" height="110%"><feTurbulence type="fractalNoise" baseFrequency=".09 .13" numOctaves="4" seed="7" result="n"/><feColorMatrix in="n" type="matrix" values="0 0 0 0 0  0 0 0 0 0  0 0 0 0 0  0 0 0 -4.2 3.0" result="m"/><feComposite in="SourceGraphic" in2="m" operator="in" result="a"/><feComponentTransfer in="SourceGraphic" result="b"><feFuncA type="linear" slope=".6"/></feComponentTransfer><feMerge><feMergeNode in="b"/><feMergeNode in="a"/></feMerge></filter>
<filter id="sh" x="-20%" y="-20%" width="140%" height="140%"><feDropShadow dx="0" dy="1.5" stdDeviation="2" flood-color="#000" flood-opacity=".85"/></filter>
</defs>'''
W,HT,CX,CY,R=640,400,320,285,235
def pt(a,r): t=math.radians(180-a); return CX+r*math.cos(t),CY-r*math.sin(t)
def taper(r,w0,a0=4,a1=176,n=80):
    o=[];i=[]
    for k in range(n+1):
        a=a0+(a1-a0)*k/n; w=w0*(math.sin(math.pi*k/n)**.55)/2+.35
        o.append(pt(a,r+w)); i.append(pt(a,r-w))
    return 'M'+' L'.join(f'{x:.2f},{y:.2f}' for x,y in o+i[::-1])+'Z'
def diamond(x,y,w,h): return f'M{x-w},{y} L{x},{y-h} L{x+w},{y} L{x},{y+h}Z'
d=[f'<ellipse cx="{CX}" cy="215" rx="318" ry="184" fill="url(#smoke)"/>','<g filter="url(#sh)"><g filter="url(#worn)" fill="url(#gold)">',f'<path d="{taper(R,5)}"/><path d="{taper(R-13,1.4,9,171)}" opacity=".7"/>']
for k in range(1,12):
    a=15*k; big=k%3==0
    x1,y1=pt(a,R-16);x2,y2=pt(a,R-(33 if big else 24)); d.append(f'<line x1="{x1:.1f}" y1="{y1:.1f}" x2="{x2:.1f}" y2="{y2:.1f}" stroke="#b3935a" stroke-width="{2.6 if big else 1.4}" stroke-linecap="round" opacity="{.95 if big else .65}"/>')
x,y=pt(90,R+1); d.append(f'<path d="{diamond(x,y-3,7,15)}"/>')
for a in(4,176):
    x,y=pt(a,R); d.append(f'<path d="{diamond(x,y+3,5,10)}"/>')
d.append(f'<path d="M50,{CY+9} L{CX-20},{CY+7.6} L{CX-20},{CY+10.4}Z M590,{CY+9} L{CX+20},{CY+7.6} L{CX+20},{CY+10.4}Z"/><path d="{diamond(CX,CY+9,12,6)}"/>')
d.append('</g></g>')
def svg(w,h,b): return f'<svg xmlns="http://www.w3.org/2000/svg" width="{w}" height="{h}" viewBox="0 0 {w} {h}">{DEF}{b}</svg>'
s=['<circle cx="128" cy="128" r="126" fill="url(#sg)"/><g filter="url(#sh)"><g filter="url(#worn)" fill="url(#gold)">']
for k in range(16):
    a=math.radians(22.5*k); long=k%2==0; r1,r2,w=(47,96,8.5) if long else (47,74,5.5)
    ux,uy=math.sin(a),-math.cos(a);vx,vy=-uy,ux; P=lambda r,o:f'{128+ux*r+vx*o:.1f},{128+uy*r+vy*o:.1f}'
    if long: s.append(f'<path d="M{P(r1,-w)} L{P(r2,0)} L{P(r1,w)}Z"/>')
    else: s.append(f'<path d="M{P(r1,-w)} Q{P(60,-w-3)} {P(r2,2)} Q{P(60,w-5)} {P(r1,w)}Z"/>')
s.append('<circle cx="128" cy="128" r="41"/></g><circle cx="128" cy="128" r="41" fill="none" stroke="#3b2a14" stroke-width="2"/><circle cx="128" cy="128" r="33" fill="none" stroke="#4a3519" stroke-width="1.6" opacity=".85"/><circle cx="128" cy="128" r="25" fill="#f0dca6" opacity=".35"/>')
for k in range(24):
    a=math.radians(15*k); s.append(f'<line x1="{128+12*math.sin(a):.1f}" y1="{128-12*math.cos(a):.1f}" x2="{128+(29 if k%2 else 24)*math.sin(a):.1f}" y2="{128-(29 if k%2 else 24)*math.cos(a):.1f}" stroke="#4a3519" stroke-width="1.3" opacity=".7"/>')
s.append('<circle cx="128" cy="128" r="7" fill="#4a3519" opacity=".8"/></g>')
cres='M154,60 A72,72 0 1 0 196,150 A56,56 0 1 1 154,60Z'
m=['<circle cx="128" cy="128" r="126" fill="url(#mg)"/><circle cx="130" cy="128" r="74" fill="url(#md)"/><clipPath id="c"><path d="'+cres+'"/></clipPath><g filter="url(#sh)"><g filter="url(#worn)"><path d="'+cres+'" fill="url(#silver)"/></g><g clip-path="url(#c)">']
for k in range(26):
    y=62+k*6; m.append(f'<path d="M40,{y} q26,9 {22+10*math.sin(k/25*math.pi):.0f},{14}" stroke="#36414d" stroke-width="1.5" fill="none" opacity=".6"/>')
m.append('</g><path d="'+cres+'" fill="none" stroke="#2c343d" stroke-width="1.8"/></g>')
g=['<defs><radialGradient id="wy"><stop offset="0" stop-color="#d0245c" stop-opacity=".85"/><stop offset=".3" stop-color="#9a1f6e" stop-opacity=".5"/><stop offset=".65" stop-color="#5a1f86" stop-opacity=".18"/><stop offset="1" stop-color="#3c1668" stop-opacity="0"/></radialGradient><linearGradient id="wl" x1="0" x2="1"><stop offset="0" stop-color="#c22a7a" stop-opacity="0"/><stop offset=".25" stop-color="#d23a86"/><stop offset=".5" stop-color="#ffb3c8"/><stop offset=".75" stop-color="#d23a86"/><stop offset="1" stop-color="#c22a7a" stop-opacity="0"/></linearGradient><filter id="wisp" x="-10%" y="-60%" width="120%" height="220%"><feTurbulence type="fractalNoise" baseFrequency=".012 .035" numOctaves="3" seed="11"/><feDisplacementMap in="SourceGraphic" scale="46" xChannelSelector="R" yChannelSelector="G"/><feGaussianBlur stdDeviation="3"/></filter></defs>',
f'<g filter="url(#wisp)"><ellipse cx="{CX}" cy="{CY+4}" rx="285" ry="52" fill="url(#wy)"/><ellipse cx="{CX-120}" cy="{CY-22}" rx="90" ry="40" fill="url(#wy)" opacity=".45"/><ellipse cx="{CX+130}" cy="{CY-26}" rx="95" ry="44" fill="url(#wy)" opacity=".5"/></g>',
f'<rect x="40" y="{CY+7.8}" width="560" height="2.4" fill="url(#wl)"/><path d="{diamond(CX,CY+9,12,6)}" fill="#e8487f"/><path d="{diamond(CX,CY+9,6,3)}" fill="#ffd3de"/>']
def shot(html,out,w,h):
    f=os.path.join(tempfile.gettempdir(),'avalonclock_'+os.path.basename(out)+'.html'); open(f,'w',encoding='utf8').write(html)
    subprocess.run([EDGE,'--headless=new','--disable-gpu','--hide-scrollbars','--force-device-scale-factor=1','--default-background-color=00000000',f'--window-size={w},{h}','--user-data-dir='+os.path.join(tempfile.gettempdir(),'avalonclock_edge'),'--screenshot='+out,'file:///'+f.replace('\\','/')],check=True,capture_output=True,timeout=90)
S='<style>html,body{margin:0;background:transparent;overflow:hidden}svg{display:block}</style>'
for n,w,h,b in(('dial',W,HT,''.join(d)),('sun',256,256,''.join(s)),('moon',256,256,''.join(m)),('wyrd',W,HT,''.join(g))): shot(S+svg(w,h,b),os.path.join(H,n+'.png'),w,h)
def face(p,ic,t,x,y,sc,al=1,wy=0):
    X,Y=pt(p*180,R); u='file:///'+H.replace('\\','/')+'/'
    sz=150
    return f'<div style="position:absolute;left:{x}px;top:{y}px;width:640px;height:400px;transform:scale({sc});transform-origin:0 0"><img src="{u}dial.png" style="position:absolute"><img src="{u}wyrd.png" style="position:absolute;opacity:{wy}"><img src="{u}{ic}.png" style="position:absolute;width:{sz}px;left:{X-sz/2}px;top:{Y-sz/2}px;opacity:{al}"><div style="position:absolute;top:303px;width:640px;text-align:center;font:34px Cinzel,Constantia,Georgia,serif;letter-spacing:4px;color:#d9c79b;text-shadow:0 2px 4px #000">{t}</div></div>'
bg='<body style="margin:0;background:linear-gradient(90deg,#8d9a8a 0 33.3%,#5a4436 33.3% 66.6%,#141b27 66.6%)">'
shot(bg+face(.32,'sun','10:24',10,20,.9)+face(.96,'sun','19:31',610,20,.9,.6,.55)+face(.5,'moon','01:10',1210,20,.9,1,.9)+face(.32,'sun','10:24',200,440,.38)+face(.96,'sun','19:31',800,440,.38,.6,.55)+face(.5,'moon','01:10',1400,440,.38,1,.9),os.path.join(H,'preview.png'),1800,620)
