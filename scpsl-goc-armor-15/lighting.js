// Near-field occlusion between adjacent paint pieces. Compare symmetric
// samples in inverse depth so that a flat sloping panel casts no shadow on itself.
function contactShade(){
 const step=Math.max(1,Math.round(H/335));
 const stride=W*step,far=step*5;
 const offsets=[step,stride,2*(step+stride),2*(stride-step),far,W*far];
 const weights=[.085,.085,.055,.055,.037,.037];
 const invScale=1/(step/H);
 for(let i=far*W;i<pixels.length-far*W;i++){
  const d=depth[i]; if(!d||!ids[i])continue;
  const x=i%W;
  if(x<far||x>=W-far)continue;
  let ao=0;
  for(let k=0;k<6;k++){
   const off=offsets[k],p=depth[i+off],q=depth[i-off];
   if(!p||!q||ids[i+off]===ids[i]&&ids[i-off]===ids[i])continue;
   const diff=(p+q-2*d)*invScale/d/(k<2?1:k<4?2.83:5);
   if(diff>.08&&diff<13)ao+=weights[k]*Math.min(1,diff-.08,(13-diff)/8);
  }
  if(ao>0){
   const c=pixels[i],m=1-ao;
   pixels[i]=0xff000000|((c&255)*m)|((((c>>8)&255)*m)<<8)|((((c>>16)&255)*m)<<16);
  }
 }
}
