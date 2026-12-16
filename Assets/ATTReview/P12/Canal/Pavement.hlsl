// Only the three limestone plates use this pass. The open water remains independent.
float3 tidalPaving(float3 w,float3 ray,float2 screen,float dist){
    float2 p=tideStreet(w);
    float x=abs(p.x);
    float time=_Time6;
    float2 q=p;
    float detail=1-smoothstep(12,42,dist);
    float grit=tideGrain(q*145)-.5;
    float flake=tideGrain(q*48)-.5;
    float rough=tideGrain(q*14.3)-.5;
    float stain=fb(q*1.79)-.5;
    float edgeNoise=(flake*.016+rough*.024+grit*.008)*detail;
    // The kerb separates a staggered limestone street from the fan of smaller quay setts.
    float gutter=abs(x-3.07);
    float kerb=1-step(.144,gutter);
    float apron=step(3.217,x);
    float2 tile=float2(.814,.462)+float2(-.394,-.197)*apron;
    float2 uv=(q+float2(.193,.027))/tile;
    uv.x+=floor(uv.y)*.5+tideHash(float2(71,floor(uv.y)))*.25;
    if(kerb>.5){uv=float2((x-3.07)/.288+.5,p.y/1.121);tile=float2(.288,1.121);}
    float2 cell=floor(uv);
    float2 center=frac(uv)-.5;
    float2 edge=(.5-abs(center))*tile;
    float seam=min(edge.x,edge.y)-max(0,.047-edge.x-edge.y)*.42+edgeNoise;
    float joint=(1-smoothstep(.002,.012,seam))*detail;
    float bevel=(1-smoothstep(.006,.036,seam))*detail;
    float block=tideHash(cell);
    float2 lip=(edge.x<edge.y?float2(sign(center.x),0):float2(0,sign(center.y)))*bevel;
    float scrape=stain*.55+.16*grit+.12*rough+.18*flake;
    float3 stone=lerp(float3(.206,.172,.175),float3(.49,.361,.253),block);
    stone=lerp(stone,float3(.57,.39,.243)*(.85+.23*block),kerb);
    stone*=.692+.87*scrape;
    stone*=1-.69*joint-.22*bevel+.16*lip.y-.12*lip.x;
    float flow=fb(q*float2(.84,.46))+stain*.32+.07*rough;
    float trace=(1-smoothstep(.032,.25,abs(gutter-.27)));
    float puddle=smoothstep(.49,.572,flow+.126*trace+.03*(1-block)-.08*kerb-.12*joint);
    float2 ripple=float2(noise(q*float2(1.8,8)+time*.117),noise(q*float2(.62,4.4)-time*.084))-.5;
    float2 slope=ripple*lerp(.127,.032,puddle)+.24*lip+float2(grit,flake)*(.083-.066*puddle);
    float2 normal=float2(-.516374*slope.x-.856363*slope.y,.856363*slope.x-.516374*slope.y);
    float3 look=reflect(ray,normalize(float3(normal.x,1,normal.y)));
    float4 mirror=SAMPLE_TEXTURE2D(_Glass7,sampler_Glass7,saturate(screen+.21*slope));
    float3 reflected=lerp(dome(look),mirror.rgb,saturate(mirror.a));
    float fr=pow(1-saturate(-ray.y),3);
    float3 light=float3(1,.48,.197);
    float beam=pow(saturate(dot(look,normalize(float3(-.82,.08,-.57)))),380);
    float sky=1-smoothstep(1.8,6.8,x);
    float plaza=(1-smoothstep(122,139,p.y));
    float shade=.42+.58*sky+.43*(1-sky)*plaza;
    shade*=1-.54*exp(-abs(x-4.52)*1.653)*plaza*(1-smoothstep(.24,1.2,abs(frac((p.y-92.829)/7.348+.5)-.5)*7.348));
    shade*=1-.63*exp(-max(0,length(p-float2(-10.21,103))-1.54)*1.88);
    float3 c=lerp(stone*(1-.54*puddle),reflected*(.58+.38*puddle),saturate(.055+.4*fr+.46*puddle-.29*joint));
    c+=light*beam*(.115+.336*puddle);
    // Bronze piping around the well and the larger plaza bays.
    float rim=abs(length(p-float2(-10.21,103))-2.63);
    float2 margin=abs(frac((p-float2(-10.21,103))/3.674+.5)-.5);
    float trim=max(1-smoothstep(.066,.092,rim),1-smoothstep(.007,.019,min(margin.x,margin.y)));
    c=lerp(c,float3(.42,.243,.098),trim*.47*plaza*smoothstep(4.2,5.2,x)*detail);
    c*=shade;
    return lerp(c,float3(.49,.209,.252),1-exp(-dist*.0033));
}
