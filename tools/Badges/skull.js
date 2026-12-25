// The German Raider's Totenkopf, after a photograph the user sent: the Imperial hussars' on their busbies, turned to the left, NO
// lower jaw, thigh bones crossed low behind it. (Not the SS's badge of 1934: that one has a jaw and stumps of bones.) A skull is
// worked out in depth, so that it has the right proportions, and painted FLAT, white on the bare steel: shaded like a rendering
// it "looks bad" on the helmet, drawn by hand it was "too cartoony".
//   node skull.js light                  (15 s)
//   node skull.js paint <out folder>     Totenkopf-1..6.png
const fs=require('fs'),path=require('path'),os=require('os');
const P=require('./png.js');
const smin=(a,b,k)=>{const h=Math.max(k-Math.abs(a-b),0)/k;return Math.min(a,b)-h*h*k*0.25}, smax=(a,b,k)=>-smin(-a,-b,k);
const ell=(p,c,r)=>{const x=p[0]-c[0],y=p[1]-c[1],z=p[2]-c[2],k0=Math.hypot(x/r[0],y/r[1],z/r[2]),k1=Math.hypot(x/r[0]**2,y/r[1]**2,z/r[2]**2);return k1<1e-9?-Math.min(...r):k0*(k0-1)/k1};
const cap=(p,a,b,r,r2=r)=>{const d=[b[0]-a[0],b[1]-a[1],b[2]-a[2]],q=[p[0]-a[0],p[1]-a[1],p[2]-a[2]],t=Math.max(0,Math.min(1,(q[0]*d[0]+q[1]*d[1]+q[2]*d[2])/(d[0]**2+d[1]**2+d[2]**2)));return Math.hypot(q[0]-d[0]*t,q[1]-d[1]*t,q[2]-d[2]*t)-(r+(r2-r)*t)};
const teeth=[...Array(8)].map((_,i)=>{const a=(i+0.5)*0.225,w=[0.052,0.045,0.047,0.045,0.047,0.05,0.05,0.05][i],l=[-0.985,-0.975,-0.985,-0.97,-0.965,-0.96,-0.95,-0.94][i];return [[0.375*Math.sin(a),-0.84,0.42+0.44*Math.cos(a)],[0.37*Math.sin(a),l,0.42+0.45*Math.cos(a)],w,[0.37*Math.sin(a),-0.6,0.42+0.42*Math.cos(a)]]});
function skull(q,o={}){
  const p=[Math.abs(q[0]),q[1],q[2]];
  let d=ell(p,[0,0.47,-0.35],[0.99,0.9,1.25]);
  d=smin(d,ell(p,[0,0.5,0.12],[0.8,0.72,0.82]),0.25);
  d=smin(d,cap(p,[0.13,0.13,0.83],[0.66,0.2,0.56],0.1,0.075),0.14);
  d=smin(d,cap(p,[0,0.1,0.84],[0,-0.2,0.95],0.085,0.06),0.09);
  d=smin(d,ell(p,[0,-0.55,0.46],[0.42,0.36,0.42]),0.14);
  d=smin(d,ell(p,[0.62,-0.23,0.5],[0.19,0.14,0.2]),0.1);
  d=smin(d,cap(p,[0.3,-0.4,0.68],[0.62,-0.24,0.56],0.1),0.1);
  d=smin(d,cap(p,[0.71,-0.16,0.5],[0.7,0.2,0.48],0.065),0.06);
  d=smax(d,-ell(p,[1.13,0.14,0.18],[0.27,0.4,0.42]),0.16);
  d=smin(d,cap(p,[0.72,-0.23,0.42],[0.93,-0.2,-0.42],0.055),0.09);
  d=smin(d,ell(p,[0.8,-0.38,-0.3],[0.15,0.27,0.2]),0.1);
  // sockets: wide, squarish, drooping outward, under a heavy brow
  const e=[p[0]-0.37,p[1]+0.045+0.16*(p[0]-0.37)*-1],ex=Math.abs(e[0])/(0.265*(o.eye||1)),ey=Math.abs(e[1])/(0.225*(o.eye||1));
  const deep=Math.max(0,Math.min(1,(0.62-p[2])/0.9)), eye=(Math.pow(Math.pow(ex+deep*0.35,2.6)+Math.pow(ey,2.6),1/2.6)-1+deep*0.6)*0.225;
  d=smax(d,-Math.max(eye,-0.35-p[2]),0.035);
  const n=smin(ell(p,[0.082,-0.455,0.9],[0.1,0.125,0.6]),ell(p,[0,-0.29,0.9],[0.085,0.2,0.6]),0.08);
  d=smax(d,-Math.max(n,0.2-p[2]),0.02);
  d=smin(d,cap(p,[0,-0.3,0.72],[0,-0.55,0.8],0.012),0.01);
  d=smax(d,-ell(p,[0.27,-0.5,0.98],[0.09,0.13,0.14]),0.1);
  for(const [a,b,r,c] of teeth){ d=smin(d,cap(p,c,a,0.03,0.045),0.05); }
  d=smax(d,-1*(p[1]+0.86),0.03);
  for(const [a,b,r] of teeth) d=Math.min(d,cap(p,a,b,r*0.93,r*0.8));
  if(!o.jaw)return d;
  // the lower jaw
  let j=ell(p,[0,-1.36,0.6],[0.3,0.15,0.2]);
  j=smin(j,cap(p,[0.14,-1.32,0.68],[0.6,-1.08,0.05],0.115,0.105),0.12);
  j=smin(j,cap(p,[0,-1.2,0.72],[0.36,-1.14,0.42],0.09),0.1);
  j=smin(j,cap(p,[0.62,-1.06,0.02],[0.73,-0.42,-0.06],0.105,0.075),0.1);
  j=smax(j,-ell(p,[0,-1.27,0.98],[0.2,0.05,0.12]),0.06);
  for(const [a,b,r] of teeth){ const f=[a[0]*0.96,0,(a[2]-0.42)*0.95+0.42]; j=Math.min(j,cap(p,[f[0],-1.035,f[2]],[f[0],-1.15,f[2]],r*0.8,r*0.86)); }
  return Math.min(d,j);
}
exports.skull=skull;
function bones(q,o){ // two thigh bones crossed behind
  let d=9;
  for(const s of [-1,1]){
    const g=o.thick||1,c=Math.cos(o.tilt),n=Math.sin(o.tilt)*s, x=q[0]*c+(q[1]-o.y)*n, y=-q[0]*n+(q[1]-o.y)*c, z=q[2]-o.z-(s>0?0.12:0), L=o.half, b=0.05*(x/L)**2;
    let e=cap([x,y-b,z],[-L,0,0],[L,0,0],0.075*g);
    const k=1+0.35*Math.min(1,Math.abs(x)/L)**4; e-=0.075*g*(k-1);
    // the end of the hip: head and trochanter; the knee's: two knuckles
    e=smin(e,ell([x,y,z],[-L-0.07*g,0.13*g,0.02],[0.125*g,0.12*g,0.12*g]),0.07); e=smin(e,ell([x,y,z],[-L-0.06*g,-0.08*g,0],[0.1*g,0.1*g,0.1*g]),0.08);
    e=smin(e,ell([x,y,z],[L+0.05*g,0.09*g,0.03],[0.13*g,0.09*g,0.11*g]),0.05); e=smin(e,ell([x,y,z],[L+0.05*g,-0.09*g,0.03],[0.125*g,0.092*g,0.11*g]),0.05);
    d=Math.min(d,e);
  } return d;
}
exports.bones=bones;
const rot=(p,yaw,pitch)=>{ // from the picture into the skull's own space
  const cy=Math.cos(yaw),sy=Math.sin(yaw),cp=Math.cos(pitch),sp=Math.sin(pitch);
  const y=p[1]*cp-p[2]*sp,z=p[1]*sp+p[2]*cp; return [p[0]*cy-z*sy,y,p[0]*sy+z*cy]; };
exports.scene=o=>p=>Math.min(skull(rot(p,o.yaw,o.pitch),o),o.bones?bones(p,o.bones):9);
const norm=v=>{const l=Math.hypot(...v);return v.map(x=>x/l)};
exports.light=(o,x,y)=>{ const f=exports.scene(o); let z=1.6,hit=false;
  for(let i=0;i<80&&z>-1.7;i++){const d=f([x,y,z]);if(d<0.0025){hit=true;break}z-=d*0.8;}
  if(!hit)return null; const p=[x,y,z],e=0.012;
  const n=norm([f([x+e,y,z])-f([x-e,y,z]),f([x,y+e,z])-f([x,y-e,z]),f([x,y,z+e])-f([x,y,z-e])]);
  let ao=0,w=1,sum=0; for(let i=1;i<=6;i++){const h=0.05*i*i*0.45+0.02;ao+=w*Math.max(0,h-f([x+n[0]*h,y+n[1]*h,z+n[2]*h]))/h;sum+=w;w*=0.85;} ao=Math.max(0,1-1.5*ao/sum);
  const deep=o.flat?0:inHole(o,p); const L=norm(o.sun||[-0.5,0.75,0.75]); let sh=1; for(let t=0.05;t<1.6;){const d=f([x+L[0]*t,y+L[1]*t,z+L[2]*t]);if(d<0.004){sh=0;break}sh=Math.min(sh,9*d/t);t+=Math.max(0.03,d);}
  return {z,ao,n,q:rot(p,o.yaw,o.pitch),hole:deep,v:(1-0.93*deep)*0.30*ao+(1-0.93*deep)*0.10*ao*Math.max(0,n[2])+(1-0.93*deep)*0.75*Math.max(0,n[0]*L[0]+n[1]*L[1]+n[2]*L[2])*(0.35+0.65*Math.max(0,sh))*(0.45+0.55*ao)*1}; };
const inHole=(o,p)=>{const q=rot(p,o.yaw,o.pitch),x=Math.abs(q[0]);const e=Math.pow(Math.pow(Math.abs(x-0.37)/(0.25*(o.eye||1)),2.6)+Math.pow(Math.abs(q[1]+0.045-0.16*(x-0.37))/(0.21*(o.eye||1)),2.6),1/2.6);const n=Math.min(Math.hypot((x-0.08)/0.1,(q[1]+0.455)/0.125),Math.hypot(x/0.085,(q[1]+0.29)/0.2));if(Math.min(e,n)>1.05||q[2]>0.6)return 0;return Math.min(1,(0.6-q[2])/0.22)};

const W=320,HT=272,S=2;
const VIEW={yaw:-0.36,pitch:0.08,eye:0.88,sun:[-0.5,0.75,0.75],bones:{tilt:0.36,y:-0.74,z:-0.35,half:1.12,thick:1.45},up:1.44,unit:94};
const file=path.join(os.tmpdir(),'totenkopf.bin'),w=W*S,h=HT*S;
// Between two teeth.
const between=q=>{if(q[1]>-0.8||q[2]<0.35)return 0;const a=Math.atan2(Math.abs(q[0])/0.375,(q[2]-0.42)/0.44)/0.225;return a<8.2&&Math.abs(a-Math.round(a))<0.15?1:0};
if(process.argv[2]==='light'){
  const out=new Float32Array(w*h*5);
  for(let j=0;j<h;j++)for(let i=0;i<w;i++){const x=(i+0.5-w/2)/(VIEW.unit*S),y=VIEW.up-(j+0.5)/(VIEW.unit*S),r=exports.light(VIEW,x,y),k=(j*w+i)*5; out[k]=r?r.z:-9; if(r){out[k+1]=Math.max(r.hole,between(r.q));out[k+2]=r.ao;out[k+3]=Math.max(0,-0.3*r.n[0]+0.42*r.n[1]+0.86*r.n[2]);out[k+4]=Math.max(0,-0.62*r.n[0]+0.5*r.n[1]+0.6*r.n[2]);}}
  fs.writeFileSync(file,Buffer.from(out.buffer));
}
if(process.argv[2]==='paint'){
  const b=fs.readFileSync(file),m=new Float32Array(b.buffer.slice(b.byteOffset,b.byteOffset+b.length));
  const blur=(a,r)=>{for(let pass=0;pass<2;pass++){const o=new Float32Array(a.length);for(let y=0;y<h;y++)for(let x=0;x<w;x++){let s=0,n=0;for(let d=-r;d<=r;d++){const X=pass?x:x+d,Y=pass?y+d:y;if(X<0||Y<0||X>=w||Y>=h)continue;s+=a[Y*w+X];n++}o[y*w+x]=s/n}a=o}return a};
  // Bare steel between what lies before and what behind.
  const gap=r=>{const g=new Float32Array(w*h);for(let y=0;y<h;y++)for(let x=0;x<w;x++){const z=m[(y*w+x)*5];if(z<-5)continue;for(let q=0;q<12;q++){const X=Math.round(x+r*Math.cos(q*Math.PI/6)),Y=Math.round(y+r*Math.sin(q*Math.PI/6));if(X<0||Y<0||X>=w||Y>=h)continue;if(m[(Y*w+X)*5]-z>0.22){g[y*w+x]=1;break}}}return g};
  // side: which light; less: how much of it is left bare; grey: a second, thinner coat in the half shadow.
  const looks=[{side:3,less:0.5,soft:1,gap:4},{side:3,less:0.6,soft:1,gap:5},{side:4,less:0.42,soft:1,gap:4},{side:3,less:0.42,soft:1,gap:4,grey:0.66},{side:3,less:0.5,soft:1,gap:4,wear:0.09},{side:3,less:0.52,soft:3,gap:6}];
  looks.forEach((l,n)=>{ const lit=new Float32Array(w*h),is=new Float32Array(w*h),g=gap(l.gap);
    for(let k=0;k<w*h;k++){const z=m[k*5]; is[k]=z<-5||g[k]?0:1; lit[k]=z<-5?0:m[k*5+1]>0.35?0:0.42*m[k*5+2]+0.58*m[k*5+l.side];}
    const v0=blur(lit,l.soft),v1=blur(lit.map((_,k)=>m[k*5]<-5?0:1),l.soft),v=v0.map((x,k)=>x/Math.max(0.01,v1[k])),e=blur(is,Math.max(1,l.soft-1));
    P.write(path.join(process.argv[3],'Totenkopf-'+(n+1)+'.png'),W,HT,(X,Y)=>{ let a=0,c=0; const fx=X,fy=Y;
      const spot=0.6*P.noise(fx/13,fy/13,7)+0.4*P.noise(fx/4,fy/4,9);
      for(let p=0;p<S;p++)for(let q=0;q<S;q++){const k=(Y*S+p)*w+X*S+q; if(e[k]<0.5||v[k]<l.less||spot<0.2+(l.wear||0))continue; a++; c+=l.grey&&v[k]<l.grey?0.58:1;}
      const t=0.84+0.16*(P.noise(X/2.4,Y/2.4,5)*0.6+P.noise(X/24,Y/24,6)*0.4); if(!a)return [212*t,207*t,192*t,0]; c=c/a*t; return [212*c,207*c,192*c,255*a/(S*S)]; }); });
}
