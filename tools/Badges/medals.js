// The medals that come up under the line about whom he got (KillText): struck in relief, worked out as heights
// and lit from the upper left, on a ribbon.
//   node medals.js <out folder>     Overkill.png, Executed.png (256 x 256)
const path=require('path'),P=require('./png.js');
const W=256,S=3,N=W*S;
const clamp=(v,a=0,b=1)=>Math.max(a,Math.min(b,v)),mix=(a,b,t)=>a.map((v,i)=>v+(b[i]-v)*t),smooth=(a,b,v)=>{const t=clamp((v-a)/(b-a));return t*t*(3-2*t)};
const seg=(x,y,a,b)=>{const dx=b[0]-a[0],dy=b[1]-a[1],t=clamp(((x-a[0])*dx+(y-a[1])*dy)/(dx*dx+dy*dy||1));return Math.hypot(x-a[0]-dx*t,y-a[1]-dy*t)};
// How deep inside a polygon.
const poly=(x,y,r)=>{let d=9,s=false;for(let i=0,j=r.length-1;i<r.length;j=i++){d=Math.min(d,seg(x,y,r[j],r[i]));if(r[i][1]>y!==r[j][1]>y&&x<(r[j][0]-r[i][0])*(y-r[i][1])/(r[j][1]-r[i][1])+r[i][0])s=!s}return s?d:-d};
const box=(x,y,w,h)=>Math.min(w-Math.abs(x),h-Math.abs(y));
const turn=(x,y,deg)=>{const a=deg*Math.PI/180,c=Math.cos(a),s=Math.sin(a);return[x*c-y*s,x*s+y*c]};
const mirror=h=>h.concat(h.slice().reverse().map(p=>[-p[0],p[1]]));

const BRONZE=[176,122,58],BRASS=[214,170,88],STEEL=[172,178,186],DARK=[92,96,104];
const enamel=(c,h)=>({h,c,shine:0.75,tight:60,metal:0});
const metal=(c,h,shine=0.9)=>({h,c,shine,tight:18,metal:1});

// The ribbon, folded to a point at its foot, and the ring it hangs on. stripes: across x, 0 in the middle to 1.
const cloth=mirror([[0.37,0.97],[0.37,0.47],[0.0,0.2]]);
function ribbon(x,y,stripe){
  const d=poly(x,y,cloth); let out=null;
  if(d>0){ const weave=0.004*Math.sin(y*420)+0.002*Math.sin(x*380),fold=0.012*Math.sin(x*9+1)+0.01*Math.sin(x*17+y*2);
    out={h:0.03+Math.min(d,0.015)+weave+fold,c:stripe(Math.abs(x)/0.37),shine:0.06,tight:6,metal:0}; }
  if(d>0&&y>0.915) out=metal(BRASS.map(v=>v*0.8),0.06+Math.min(0.03,Math.min(0.97-y,y-0.915)*1.6));
  const r=0.022-Math.abs(Math.hypot(x,y-0.2)-0.062); if(r>0) out=metal(DARK,0.08+Math.sqrt(r*(0.044-r))); return out; }

const rays=[]; for(let i=0;i<32;i++){const long=i%4===0,short=i%4===2,a=i*Math.PI/16; rays.push([Math.sin(a)*(long?0.57:short?0.47:0.3),Math.cos(a)*(long?0.57:short?0.47:0.3)]);}
const shell=mirror([[0.0,0.2],[0.022,0.17],[0.04,0.115],[0.048,0.06],[0.048,-0.15],[0.058,-0.155],[0.058,-0.18]]);

function overkill(x,y){
  const Y=y+0.4; let m=ribbon(x,y,t=>t>0.86?[44,38,34]:t>0.62?[190,166,116]:t>0.5?[44,38,34]:[128,30,28]);
  const d=poly(x,Y,rays); if(d>0) m=metal(BRONZE,0.05+d*1.25);
  const r=Math.hypot(x,Y);
  if(r<0.262){ m=metal(BRASS,0.16+0.5*Math.sqrt(Math.max(0,0.02*0.02*1.4-(r-0.243)**2)));
    if(r<0.222){ m=enamel([30,27,28],0.14+0.05*(0.222*0.222-r*r));
      for(const a of [38,-38]){ const [u,v]=turn(x,Y,a),s=poly(u,v,shell); if(s>0){ const round=Math.sqrt(Math.max(0,0.0026-u*u)); m=metal(v>0.05?[196,112,70]:BRASS,0.165+round*0.9+(a>0?0.018:0)); if(Math.abs(v-0.052)<0.007)m.h-=0.012; if(v<-0.13&&v>-0.148)m.h-=0.014; } } } }
  return m; }

const blade=mirror([[0.0,-0.53],[0.03,-0.43],[0.048,-0.3],[0.05,0.13]]);
function executed(x,y){
  const Y=y+0.345; let m=ribbon(x,y,t=>t>0.84?[150,146,138]:t>0.3?[34,33,36]:t>0.2?[150,146,138]:[122,24,24]);
  const a=Math.atan2(Y,x),r=Math.hypot(x,Y),edge=0.445+0.006*Math.cos(a*56);
  if(r<edge){ m=metal(DARK,0.05+Math.min(edge-r,0.03)*1.5);
    if(r<0.405) m=metal(DARK,0.075-0.02*smooth(0.4,0.385,r));
    if(r<0.385) m=enamel([104,20,20],0.05+0.03*(0.385*0.385-r*r)+0.0025*Math.cos(a*36)*smooth(0.05,0.3,r)); }
  const b=poly(x,Y,blade); if(b>0) m=metal(STEEL,0.12+Math.min(b,0.05)*1.5-(Math.abs(x)<0.008&&Y>-0.3?0.012:0),1);
  const g=box(x,Y-0.15,0.175-0.02*Math.abs(Y-0.15)/0.03,0.028); if(g>0) m=metal(BRASS,0.17+Math.min(g,0.02)*1.6);
  const grip=box(x,Y-0.255,0.036,0.085); if(grip>0) m={h:0.17+Math.sqrt(Math.max(0,0.0014-x*x))*1.1+0.006*Math.sin((Y+x*0.5)*190),c:[70,46,30],shine:0.25,tight:14,metal:0};
  const k=Math.hypot(x,Y-0.365); if(k<0.05) m=metal(BRASS,0.17+Math.sqrt(0.0025-k*k)*0.9);
  return m; }

function strike(name,shape){
  const h=new Float32Array(N*N),mat=new Array(N*N);
  for(let j=0;j<N;j++)for(let i=0;i<N;i++){const x=(i+0.5)/N*2-1,y=1-(j+0.5)/N*2,m=shape(x,y);mat[j*N+i]=m;h[j*N+i]=m?m.h+(m.metal?0.0035*(P.noise(i/9,j/9,3)-0.5)+0.002*(P.noise(i/2.6,j/2.6,4)-0.5):0):0;}
  // How much higher it is round about: dirt lies there, and less light comes in.
  const soft=(R)=>{const a=new Float32Array(N*N),b=new Float32Array(N*N);for(let j=0;j<N;j++){let s=0;for(let i=-R;i<N;i++){if(i+R<N)s+=h[j*N+i+R];if(i-R-1>=0)s-=h[j*N+i-R-1];if(i>=0)a[j*N+i]=s/(2*R+1)}}for(let i=0;i<N;i++){let s=0;for(let j=-R;j<N;j++){if(j+R<N)s+=a[(j+R)*N+i];if(j-R-1>=0)s-=a[(j-R-1)*N+i];if(j>=0)b[j*N+i]=s/(2*R+1)}}return b};
  const near=soft(7),L=[-0.48,0.62,0.62],Hv=(()=>{const v=[L[0],L[1],L[2]+1],l=Math.hypot(...v);return v.map(a=>a/l)})();
  const at=(i,j)=>h[clamp(j,0,N-1)*N+clamp(i,0,N-1)],lit=new Float32Array(N*N*4);
  for(let j=0;j<N;j++)for(let i=0;i<N;i++){const k=j*N+i,m=mat[k];if(!m)continue;
    const px=2/N,same=(a,b)=>mat[clamp(b,0,N-1)*N+clamp(a,0,N-1)]?at(a,b):h[k]-0.02;
    let nx=-(same(i+1,j)-same(i-1,j))/(2*px),ny=(same(i,j+1)-same(i,j-1))/(2*px),l=Math.hypot(nx,ny,1);nx/=l;ny/=l;const nz=1/l;
    const dif=Math.max(0,nx*L[0]+ny*L[1]+nz*L[2]),spec=Math.pow(Math.max(0,nx*Hv[0]+ny*Hv[1]+nz*Hv[2]),m.tight);
    const deep=clamp((near[k]-h[k])*16),worn=clamp((h[k]-near[k])*12),old=P.noise(i/30,j/30,7)*0.6+P.noise(i/7,j/7,8)*0.4;
    let c=m.c; if(m.metal){c=mix(c,c.map(v=>v*0.42),clamp(deep*0.9+0.35*smooth(0.55,0.8,old)));c=mix(c,[236,222,192],worn*0.35);} else c=c.map(v=>v*(0.86+0.24*old)*(1-0.55*deep));
    // Bare metal shows the sky above and the dark ground below.
    const sky=m.metal?0.42+0.5*smooth(-0.55,0.6,ny):0.55,light=sky+0.85*dif;
    for(let q=0;q<3;q++)lit[k*4+q]=c[q]*light*0.86+255*spec*m.shine*(m.metal?0.42:0.3)*(1-deep);lit[k*4+3]=1;}
  P.write(path.join(process.argv[2],name+'.png'),W,W,(X,Y)=>{let r=0,g=0,b=0,a=0;for(let v=0;v<S;v++)for(let u=0;u<S;u++){const k=((Y*S+v)*N+X*S+u)*4;if(lit[k+3]){r+=lit[k];g+=lit[k+1];b+=lit[k+2];a++}}
    return a?[r/a,g/a,b/a,255*a/(S*S)]:[40,34,28,0]});
}
strike('Overkill',overkill);strike('Executed',executed);
