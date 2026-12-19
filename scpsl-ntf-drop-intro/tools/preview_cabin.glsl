// Object-space stitching, woven webbing and milled aluminium details.
// A derivative footprint keeps fine grooves from shimmering at long range.
float inset(float distance,float halfWidth) {
    float dx=max(.00001, fwidth(distance));
    return 1.-smoothstep(halfWidth-dx*.65,halfWidth+dx*.65,abs(distance));
}
float periodic(float a, float halfWidth){
    float dx=max(.00001,fwidth(a));
    float v=abs(fract(a+.5)-.5);
    return mix(1.-smoothstep(halfWidth-.5*dx,halfWidth+.5*dx,v),2.*halfWidth,smoothstep(.25,1.,dx));
}
float cutout(vec2 d,vec2 ext,float radius) {
    vec2 q=abs(d)-ext+radius;
    return length(max(q,0.))+min(max(q.x,q.y),0.)-radius;
}

void interiorFinish(inout vec3 base,inout float rough,inout vec3 norm,vec3 grain,vec3 worn) {
    // The last four sets of thirteen transforms belong to the operators.
    int actorGroup=instanceIndex-(GROUPS-52);
    if (actorGroup>=0) {
        int joint=actorGroup%13;
        int uniformID=actorGroup/13;
        vec3 surface=local/max(extent,vec3(.00001));
        vec2 clothUv=vec2(local.x+local.z*.67,local.y+.28*local.z);
        vec2 fabric=clothUv*vec2(127.,182.);
        if(kind==2 && joint>=2 && joint!=12) {
            // Articulated insulated sleeves: oblique compression folds around
            // the joints, with a brighter worn edge and a diagonal seam.
            float cylinder=atan(local.x,local.z);
            vec2 field=vec2(cylinder*.076,local.y);
            float crease=field.y*114.+sin(cylinder*2.4+local.y*19.)*1.24+worn.r*.61;
            float fold=sin(crease)*(.45+.45*cos(9.*local.y));
            float seam=periodic((cylinder+local.y*1.6)/3.141593+.39,.012);
            float grainMix=textureLod(grainMap,field*vec2(.084,.127),.4).x;
            float pattern=texture(grainMap,field*vec2(.065,.079)).b;
            float multi=smoothstep(.57,.63,pattern);
            float shadow=1.-smoothstep(.31,.35,pattern);
            base*=.86+.18*fold+.24*grainMix+.24*multi-.27*shadow-.59*seam;
            norm.y+=.114*cos(crease)+.059*fold;
            base+=vec3(.004,.003,.002)*multi;
            rough=.78;
        }
        if(kind==0 && joint!=1 && joint!=12) {
            vec2 b=extent.xy-abs(local.xy);
            float seam=min(b.x,b.y);
            float line=inset(seam-.008,.00083);
            float running=periodic((b.x<b.y?local.y:local.x)*182.,.29);
            base*=1.-.42*inset(seam-.0063,.0029);
            base+=vec3(.065,.062,.053)*running*line;
            if(joint==0 && extent.y>.066 && extent.y<.227 && extent.x>.027) {
                // Horizontal MOLLE ladders, vertical bar tacks, steel press studs.
                vec2 cell=vec2(local.x/.042,local.y/.033);
                vec2 f=fract(cell+.5)-.5;
                float gap=periodic(cell.y,.078);
                float tack=periodic(cell.x,.045);
                float stitch=periodic((local.y-.004)*29.,.029)*periodic(local.x*167.,.32);
                float dent=1.-smoothstep(.03,.11,length(f-vec2(.21,-.16)));
                base*=.81+.17*cos(f.y*6.28)-.42*gap-.24*tack;
                base+=vec3(.026,.021,.015)*stitch+vec3(.043,.039,.031)*dent;
                norm+=vec3(tack*.13,sin(f.y*6.28)*.17,.0);
            }
        }
        if(joint==1 && kind==2 && extent.x>.14) {
            float lon=atan(local.x,local.z);
            float strap=periodic(1.11*lon,.033);
            float lip=inset(local.y-.004,.019);
            base=mix(base,base*.38,lip);
            base*=1.-.5*strap;
            float bolt=inset(local.y-.005,.003)*periodic(lon*1.45,.034);
            base+=vec3(.118)*bolt;
            norm.y+=.13*inset(local.y-.024,.002);
        }
        if(joint==1 && kind==0 && extent.z<.025 && extent.x>.048) {
            // Recessed ballistic glass. The luminous strip sits on the lens,
            // with darker edges and reflections at the temple.
            vec2 edge=extent.xy-abs(local.xy);
            float border=inset(min(edge.x,edge.y)-.002,.003);
            base*=1.-.79*border;
            base+=vec3(.008,.012,.014)*smoothstep(.51,.73,surface.y);
            rough=.17;
        }
        // Rubber seal and perforated filter housings, keyed to the original
        // respirator assembly. Surface coordinates rotate with each head.
        if(joint==1 && kind==1) {
            vec2 p=local.xz;
            float rad=length(p)/extent.x;
            float fin=periodic(atan(p.x,p.y)*2.865,.21);
            float vent=inset(rad-.57,.32);
            float ring=inset(rad-.86,.069)+inset(rad-.32,.058);
            base=base*(1.-.88*vent*fin)+vec3(.102,.115,.133)*ring;
            norm.x+=.061*vent*fin;
        }
        if(joint==1 && kind==2 && extent.x>.07 && extent.x<.09) {
            float groove=periodic(local.y*95.,.154);
            float intake=inset(abs(local.x)-.039,.016);
            base*=1.-.74*(groove*intake);
            base+=vec3(.017)*inset(local.y-.012,.002);
        }
        if(joint==1 && kind==0 && extent.x<.036 && extent.y>.035) {
            vec2 d=local.xy/extent.xy;
            float slit=periodic(d.y*2.08,.142)*inset(d.x,.82);
            base*=1.-.81*slit;
            base+=vec3(.021,.017,.014)*inset(abs(d.x)-.84,.082);
        }
        if((joint==3 || joint==8) && kind==0 && extent.x<.06) {
            float jointLine=periodic(local.y*39.,.091);
            float pad=inset(local.x,.028);
            base*=1.-.84*jointLine;
            base+=vec3(.021,.019,.016)*pad*(1.-jointLine);
        }
        if((joint==2 || joint==7) && kind==0 && extent.z<.009) {
            float bar=inset(local.x-.006,.003)+inset(local.x+.006,.003);
            float trace=inset(abs(local.x)-.023,.0014)*inset(local.y,.01);
            base*=.19+.76*bar+.43*trace;
        }
        if(joint==0 && kind==1 && extent.y>.09) {
            float band=inset(abs(local.y)-.043,.006);
            float stencil=periodic(local.y*117.,.17)*inset(local.y,.022);
            base=mix(base,vec3(.224,.226,.219),.71*band+.32*stencil);
        }
        if(joint==0 && kind==0 && extent.z>.075 && local.z<0.) {
            float seam=periodic(local.y*31.5,.09);
            float bar=periodic(local.x*22.7,.051);
            base*=1.-.64*seam-.21*bar;
            float zip=inset(local.x,.003);
            base+=vec3(.027,.029,.031)*zip;
        }
        if(joint==12 && kind==0) {
            float slot=periodic(local.x*39.,.2)*(1.-smoothstep(.27,.52,abs(surface.y)));
            float lip=inset(abs(surface.y)-.82,.06);
            base*=1.-.75*slot+.19*lip;
            base+=vec3(.026,.026,.024)*lip;
            norm.x+=.11*slot;
            rough=.42;
        }
        float grainWeave=periodic(fabric.x,.156)*periodic(fabric.y,.31);
        if(rough>.47) base*=.94+.25*grainWeave;
        return;
    }
    if (kind!=0) return;
    if (extent.x>1.15 && extent.x<1.28 && extent.z>4.9 && extent.y<.10) {
        // Recessed central duct and the reinforcing ribs in the overhead skin.
        float duct=inset(local.x,.33);
        float rail=inset(abs(local.x)-.34,.034);
        float louvers=periodic(local.z*13.7,.16);
        float trim=periodic(local.z*1.15,.032);
        base*=1.-.69*duct*louvers-.51*trim;
        base+=vec3(.011,.012,.014)*rail;
        norm.z+=.24*duct*louvers;
    } else if(extent.x>.35 && extent.y<.135 && extent.z>.78) {
        // Paired tie-downs and longitudinal roller guides on the load deck.
        vec2 f=vec2(fract(local.x/.38+.5)-.5,fract(local.z/.49+.5)-.5);
        vec2 d=vec2(f.x*.38,f.y*.49);
        float join=max(periodic(local.z/.49+.5,.012),periodic(local.x/.38+.5,.014));
        float plate=cutout(d,vec2(.132,.186),.026);
        float border=inset(plate,.009);
        float recess=1.-smoothstep(-.006,.006,plate);
        float ring=length(vec2(d.x,d.y-.063));
        float tie=inset(ring-.049,.007);
        float slot=inset(d.x,.015)*inset(d.y+.069,.055);
        float bolt=1.-smoothstep(.005,.011,length(abs(d)-vec2(.154,.209)));
        float grate=periodic((d.x+d.y)*63.,.22)*periodic((d.x-d.y)*63.,.22);
        float wear=texture(grainMap,local.xz*vec2(.12,.0034)).r;
        base*=.93-.36*recess-.48*border-.28*join+.18*grate+.65*wear-.38*slot;
        base+=vec3(.077,.083,.082)*(tie+bolt+.24*border);
        norm+=vec3((d.x*6.7)*(tie+.23*border),0.,d.y*3.8*border);
        rough=.415+.19*wear-.14*tie;
    } else if(extent.z>.36 && extent.y>.23) {
        // Ribbed wall liners with bolted hatches, diagonal seat webbing
        // and a broken vertical pattern on the red cargo rack.
        vec2 st=local.zy;
        float harness=max(periodic(st.x*7.4,.081),periodic(st.y*5.37,.081));
        float diamond=max(periodic((st.x+st.y)*4.,.018),periodic((st.x-st.y)*4.,.018));
        float buckle=periodic(st.x*7.4,.053)*periodic(st.y*5.37,.061);
        if(color.r>color.b*1.25 || abs(partX-1.5)<.001) {
            base=mix(base,vec3(.195,.012,.005),.74*harness);
            base*=1.-.35*diamond;
            norm.y+=.095*harness;
            base+=buckle*vec3(.14,.089,.053);
        } else {
            float lining=periodic(st.x/.42,.039);
            float rail=periodic(st.y/.55,.026);
            float bolt=rail*periodic(st.x/.105,.066);
            base*=1.-.56*lining-.33*rail+.17*diamond;
            base+=vec3(.078,.078,.074)*bolt;
            norm.y+=.078*rail;
        }
    } else if(extent.y>.42 || extent.z>.9) {
        vec2 st=vec2(local.x+local.z,local.y);
        float rail=periodic(st.x/.12,.082);
        float bolt=periodic(st.x/.12,.028)*periodic(st.y/.176,.069);
        base*=1.-.49*rail+.19*worn.g;
        base+=vec3(.089)*bolt;
    }
}
