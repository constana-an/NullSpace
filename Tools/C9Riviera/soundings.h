// Stone footings below the flooded street. The top lies under the existing
// paved floor. The piers on either side do not intrude on the walkable axis.
void soundings(){
    size_t first=faces.size();
    V z=V{-335,0,-202}.unit(),x=Y.cross(z);
    auto at=[&](float d,float y,float u){return V{240,y,70}+z*d+x*u;};
    seed=72393;
    for(int s:{-1,1}){
        for(int i=0;i<26;i++){
            float d=96.7+i*10.42f;
            float width=33+range(1,6)+(s<0?17:0);
            if(d<142)width=s<0?39:24;
            float y=-29.38-.11*sinf(i*.74);
            V p=at(d,y-2.664,s*(width+1)*.5);
            box(p,width-1,5.32,10.46,{0x74696a,QUAY},x);
            for(int j=0;j<5;j++){
                float a=d+2.085*(j-2);
                V q=at(a,y,s*width);
                box(q-Y*.617,1.072,1.254,2.063,tint(sand,range(.63,.91)),x);
                box(q+Y*.074,1.28,.19,2.075,trim,x);
                if(j==1||j==4){
                    tube(q,.918,.193,.154,ink,7);
                    tube(q+Y*.726,.131,.217,.223,gold,7);
                }
                if(j==1||j==3){
                    float r=range(1.3,3.7);
                    crag(at(a,-34.3,s*(width+1.67)),r,r*1.36,range(2.8,6.74),tint(stone,range(.53,.78)),7,3);
                }
            }
        }
        // Lower breakwater with dry-stack buttresses and mooring piles.
        for(int j=0;j<27;j++){
            float u=4.32+(j+.5f)*(s<0?1.43f:.875f);
            V p=at(91.51,-29.87,u*s);
            box(p,s<0?1.42:.868,1.356,1.42,tint(sand,range(.61,.89)),x);
            box(p+Y*.722,s<0?1.41:.86,.135,1.47,trim,x);
            if(j%4==2){
                V q=p+Y*.802;
                tube(q,1.274,.184,.16,ink);
                tube(q+Y*1.08,.124,.224,.232,gold);
                box(p-Y*1.43-Z*.086,1.26,2.59,2.12,stone,x);
            }
        }
    }
    // Terrace extensions, seawall and the small timber pier at the foot of the clock.
    for(int j=0;j<6;j++){
        V a=at(91.6-j*1.16,-29.19-.388*j,-23.75);
        box(a-Y*1.8,10.8,3.55,1.19,stone,x);
        box(a,10.86,.131,1.221,tint(trim,.76),x);
    }
    for(int j=0;j<17;j++){
        V a=at(94+j*.69,-28.82,24);
        box(a,7.37,.178,.653,tint({0x926952,TRIM},range(.65,1)),x);
        if(j%4==0)for(int s:{-1,1})tube(a+x*(3.498*s)-Y*4.13,5.54,.142,.128,ink);
    }
    // Bit 5 marks fixed masonry. Only underwater skirts of the older cliffs stretch.
    for(size_t i=first;i<faces.size();i++)faces[i].mat.kind+=32;
}
