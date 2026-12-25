// The British Raider's badge, after the Canadian Corps: a white maple leaf by itself (his wish), stencilled.
//   node leaf.js <out folder>     Maple Leaf.png
const path=require('path'),P=require('./png.js');
const W=320,HT=272,S=3;
const half=[[0,1],[0.055,0.86],[0.13,0.865],[0.115,0.755],[0.255,0.79],[0.215,0.65],[0.165,0.4],[0.285,0.485],[0.3,0.6],[0.385,0.575],[0.475,0.7],[0.5,0.565],[0.585,0.6],[0.585,0.5],[0.77,0.52],[0.655,0.4],[0.71,0.33],[0.58,0.3],[0.46,0.185],[0.57,0.17],[0.7,0.115],[0.58,0.055],[0.565,-0.03],[0.44,-0.015],[0.3,-0.1],[0.2,-0.03],[0.085,-0.055],[0.028,-0.02],[0.024,-0.2],[0.045,-0.36]];
const leaf=half.concat(half.slice(1).reverse().map(p=>[-p[0],p[1]]));
const seg=(x,y,a,b)=>{const dx=b[0]-a[0],dy=b[1]-a[1],t=Math.max(0,Math.min(1,((x-a[0])*dx+(y-a[1])*dy)/(dx*dx+dy*dy||1)));return Math.hypot(x-a[0]-dx*t,y-a[1]-dy*t)};
const poly=(x,y,r)=>{let d=9,s=false;for(let i=0,j=r.length-1;i<r.length;j=i++){d=Math.min(d,seg(x,y,r[j],r[i]));if(r[i][1]>y!==r[j][1]>y&&x<(r[j][0]-r[i][0])*(y-r[i][1])/(r[j][1]-r[i][1])+r[i][0])s=!s}return s?d:-d};
const line=(x,y,w,...p)=>{let d=9;for(let i=1;i<p.length;i++)d=Math.min(d,seg(x,y,p[i-1],p[i]));return w-d};
const veins=(x,y)=>{x=Math.abs(x);let v=line(x,y,0.013,[0,-0.02],[0,0.84]);v=Math.max(v,line(x,y,0.012,[0,0.0],[0.6,0.45]),line(x,y,0.011,[0,-0.01],[0.52,0.095]));
  return Math.max(v,line(x,y,0.008,[0,0.42],[0.14,0.66]),line(x,y,0.008,[0.24,0.18],[0.4,0.5]),line(x,y,0.008,[0.33,0.25],[0.58,0.33]),line(x,y,0.007,[0.28,0.045],[0.44,0.03]))};
const Leaf=(x,y)=>Math.min(poly(x,y,leaf),-veins(x,y));
const l={unit:176,cy:0.32,f:Leaf};
P.write(path.join(process.argv[2],'Maple Leaf.png'),W,HT,(X,Y)=>{ let a=0,t=0;
  for(let i=0;i<S;i++)for(let j=0;j<S;j++){ const px=X+(i+0.5)/S,py=Y+(j+0.5)/S,x=(px-W/2)/l.unit,y=(HT/2-py)/l.unit+l.cy,d=l.f(x,y); if(d<=0)continue;
    const spot=0.6*P.noise(px/13,py/13,18)+0.4*P.noise(px/3.5,py/3.5,19); if(spot<0.235+0.12*Math.exp(-d*l.unit/1.6))continue; a++; }
  t=P.noise(X/2.4,Y/2.4,5)*0.6+P.noise(X/24,Y/24,6)*0.4; const c=0.82+0.18*t; return [212*c,207*c,192*c,255*a/(S*S)]; });
