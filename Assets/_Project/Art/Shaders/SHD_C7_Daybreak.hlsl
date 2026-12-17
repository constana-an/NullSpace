#ifndef NULLSPACE_C7_DAYBREAK
#define NULLSPACE_C7_DAYBREAK

// Room-local metres throughout. A single design registered over the individual
// overlapping leaves of the steel safety curtain. Nothing follows the camera.
float C7Hash(float2 p)
{
    float3 q = frac(float3(p.xyx)*float3(.1031,.1030,.0973));
    q += dot(q,q.yzx+33.33);
    return frac((q.x+q.y)*q.z);
}

float C7Wash(float2 p)
{
    float2 a = floor(p);
    float2 b = smoothstep(0,1,frac(p));
    return lerp(lerp(C7Hash(a), C7Hash(a+float2(1,0)),b.x),
                lerp(C7Hash(a+float2(0,1)), C7Hash(a+1),b.x), b.y);
}

float C7Rule(float d, float w, float aa)
{
    return saturate(.5 + (w - abs(d))/aa)*saturate(2*w/aa);
}

// Dawn at the river: a radial gilt sky over stepped headlands and four
// overlapping ranks of waves. The living amber lens replaces the painted sun.
// Filtering the incised lines is essential when looking back across the stage.
void C7Daybreak(float2 p, float z, half3 view, inout half3 colour)
{
    float pixel = max(.0005, max(fwidth(p.x),fwidth(p.y)));
    float2 q = float2(p.x,6.15-p.y);
    // The jamb return is deeper than the steel. Do not project the mural onto
    // the exposed triangular strip behind 108, or into gaps between the leaves.
    if (z < -4.968 && abs(p.x) > .83)
    {
        colour *= .24;
        return;
    }
    float r = length(q);
    float theta = atan2(q.x,q.y);
    float rays = theta * (12.0/3.14159265);
    float flutes = abs(frac(rays+.5)-.5);
    float ray = 1 - smoothstep(.11,.16,flutes);
    float glint = C7Rule((flutes-.203)*r*.26,.008,pixel);
    float sun = exp2(-r*r*.23);
    float mist = exp2(-abs(p.y-2.27)*2);
    float2 plate = float2(floor((abs(p.x)-.806)/.876),sign(p.x));
    float buff = C7Wash(p*float2(1.35,1.75));
    float patina = C7Wash(p*float2(8.3,4.7));
    float fleck = C7Wash(p*float2(190,95))*saturate(.019/pixel);
    float tooth = .58 + .26*buff + .19*patina + .115*fleck + .17*C7Hash(plate);
    float leaf = lerp(.34,1,smoothstep(.25,.77,patina*.62+fleck*.27+.20*buff));
    half3 gold = half3(.91,.443,.118)*(.61+.55*leaf);
    half3 sky = lerp(half3(.008,.044,.071),half3(.042,.162,.167),saturate(1.0-r*.115));
    sky += sun*half3(.33,.13,.021) + mist*half3(.15,.073,.031);
    sky = lerp(sky, gold, ray*(.24+.61*sun) + glint*.48);
    // Staggered aureoles and punched rivets under the arch.
    float ring = C7Rule(r-.98,.011,pixel) + C7Rule(r-1.035,.006,pixel)
               + C7Rule(r-1.62,.008,pixel) + C7Rule(r-1.79,.019,pixel);
    float beading = length(float2(r-1.704,(frac(rays*3+.5)-.5)*.15));
    sky = lerp(sky,gold,saturate(ring+C7Rule(beading,.022,pixel))*.9);
    // Successive banks shift in phase. A fine gold crest sits over each
    // silhouette; wider enamel contours turn in the opposite direction below.
    [unroll] for (int i=0; i<4; i++)
    {
        float j = (float)i;
        float t = p.x*(1.18+j*.07) + j*1.92;
        float ridge = 2.37-.467*j + (.054-.006*j)*p.x*p.x
                    + .182*sin(t) + .071*sin(2.01*t+.53);
        float below = ridge - p.y;
        half3 sea = lerp(half3(.037,.184,.170),half3(.006,.023,.037),j*.32);
        float stroke = C7Rule(below,.013,pixel) + .7*C7Rule(below-.068,.005,pixel);
        float echo = C7Rule(below-.198,.008,pixel);
        sky = lerp(sky,sea*(.74+.36*exp2(-4*max(0,below))),smoothstep(-pixel,pixel,below));
        sky = lerp(sky,gold,saturate(stroke*.83 + echo*.24));
    }
    // Inlaid stepped plinth and diagonal brass return.
    float base = .278 + .032*abs(p.x);
    float foot = C7Rule(p.y-base,.012,pixel)+C7Rule(p.y-base-.055,.005,pixel);
    sky = lerp(sky,half3(.012,.037,.046),1-smoothstep(base-pixel,base+pixel,p.y));
    sky = lerp(sky,gold,.74*foot);
    // Reflection only on the leaf; the central limestone hot spot must not
    // punch through the enamel. Retain the local irradiance of the old bake.
    // A soft arch shadow wraps the upper curve. The right-hand door number is
    // mounted off the casing: preserve the gap underneath its board.
    float halfWidth = abs(p.x);
    float crown = 5.28+1.8*sqrt(saturate(1-p.x*p.x/30.8));
    float hood = saturate(min(crown-p.y,5.27-halfWidth)*1.72);
    float2 label = abs(p-float2(4.24,3.092))-float2(.55,.333);
    float shade = 1-.80*exp2(-length(max(label,0))*13);
    float seam = abs(frac((halfWidth-.806)/.876)-.5)*.876;
    float rail = halfWidth < .806 ? .806-halfWidth : .405-seam;
    float rebate = exp2(-max(0,rail)*20);
    float facet = C7Rule(rail-.039,.008,pixel);
    shade *= .42+.58*hood;
    shade *= .41+.59*smoothstep(.14,.72,p.y);
    shade *= 1-.46*rebate;
    float light = dot(colour,half3(.31,.54,.15));
    float facing = saturate(.92-.06*view.x+.04*view.y);
    float side = smoothstep(1.0,5.22,abs(p.x));
    float illum = (.58+.43*saturate(light*4))*(1-.30*side)*(.66+.34*smoothstep(.23,4,p.y));
    float gloss = exp2(-16*abs(.44*view.x-.23+.055*p.x-.022*patina));
    // A very narrow moving light on brushed ridges; the central painting
    // stays readable even where the former specular streak was at its worst.
    float glancing = exp2(-13*abs(view.x+.132*p.x+.20-.08*patina));
    float ripple = exp2(-18*abs(view.y+.72-.061*p.y-.014*patina));
    float ridge = (glancing*.8 + ripple*.17)*(.52+.46*leaf);
    // A shallow embossed roll to the gilt wave crests above the foot rail.
    float grain = C7Wash(p*float2(35,168));
    float edgeLight = saturate(5*(sky.r-sky.b))*saturate(2.87-p.y);
    sky += edgeLight * gold * (.13+.70*glancing) * (.4+.6*grain);
    float halo = exp2(-max(0,r-.63)*2.24);
    colour = sky*tooth*(illum*facing*1.09 + .20*gloss + ridge*.22)
           + min(colour,.083)*.095 + gold*(.33*facet+.145*ridge*facet+.26*halo);
    colour *= shade;
    colour *= 1-.57*exp2(-max(r-.573,0)*29);
}

// Limewashed machine passage. The old map repeated identical mortar every
// few rows. Keep its overall reflectance but rebuild the bond, joint wear,
// chips, pipe shadows and overpainting in metres, on the two long walls only.
void C7Brick(float3 p, half3 face, bool dado, inout half3 base, inout half3 normal, inout half gloss)
{
    float2 xy = p.xy;
    bool north = p.z>0;
    xy.x += north ? 8.09 : -12.7;
    float2 pixel = max(fwidth(xy),.0003);
    float2 size = float2(.366,.157);
    float2 cell = (xy+float2(0,.032)) / size;
    float course = floor(cell.y);
    // Two courses of headers over the beam ledge; a wider, older batch in
    // the repair bay. Jamb returns already have actual staggered masonry.
    if (course == 6 || course == 18) { cell.x *= 1.96; size.x /= 1.96; }
    cell.x += frac(course*.5)+.073*C7Hash(float2(course,.418));
    float2 d = (frac(cell)-.5)*size;
    float seed = C7Hash(floor(cell));
    float wash = C7Wash(xy*float2(.49,.83));
    float patch = C7Wash(xy*float2(2.11,2.94));
    float brush = C7Wash(xy*float2(22,13));
    float grit = (C7Wash(xy*147)-.5)*saturate(.018/max(pixel.x,pixel.y));
    float2 edge = .5*size-abs(d) - .0058 - .0028*(brush+grit-.5);
    // Recessed mortar under a light above. The upper arris of each brick
    // catches a thin cool line; the lower arris shadows the bed joint.
    float2 band = saturate(1-abs(edge-.004)/(.0065+pixel))*saturate(.022/pixel);
    float catchLight = .37*band.y*sign(d.y) + .14*band.x*sign(d.x);
    float underLip = .31*saturate(1-abs(edge.y-.003)/(.014+pixel.y))*step(d.y,0);
    float fracture = saturate(1-min(edge.x,edge.y)/.027)*smoothstep(.56,.88,brush+.19*grit);
    float2 joint = saturate(.5-edge/pixel)*saturate(.011/pixel);
    float gap = max(joint.x,joint.y);
    float2 bevel = band;
    float damage = smoothstep(.71,.93,.44*wash+.24*patch+.25*seed+.13*brush+.15*grit);
    float scar = .21*damage + fracture*.38;
    // Rub marks concentrate at case height, not in equally spaced rust clouds.
    float scrape = exp2(-abs(p.y-.694+.009*patch)*89)*smoothstep(.42,.88,brush+wash*.44);
    scar += .6*scrape;
    float vertical = saturate(1.5-abs(p.y-.88)*2);
    float streak = C7Wash(float2(xy.x*12,xy.y*.72));
    float stain = .37*wash + .09*patch + .19*streak + .09*brush;
    float fibre = .51+.47*seed+.19*brush+.14*grit;
    half3 enamel = dado ? half3(.077,.112,.104) : half3(.398,.364,.307);
    half3 exposed = dado ? half3(.069,.054,.044) : half3(.222,.135,.09);
    half3 clay = lerp(enamel,exposed,scar*.89);
    float foot = saturate(1-exp2(-p.y*9));
    base = lerp(clay,half3(.066,.066,.058),gap*.92) * fibre * (1.25-.77*stain);
    base *= 1 + catchLight - underLip - .26*fracture;
    base *= (.64+.36*foot)*(1-.26*vertical*streak);
    normal = normalize(face + half3(.24*bevel.x*sign(d.x)+.074*grit,
                                     .28*bevel.y*sign(d.y)+.087*(brush-.5),0));
    gloss = (dado ? .43 : .246) * (.77+.42*seed) * (1-.67*gap-.23*damage);

    // Two sealed transoms between the existing steel posts. The old
    // relieving arch sits ON the dado, not on the floor: no false doorway.
    // Radius from span and rise, and a fan of tapered lime joints cut
    // through the original courses. Widths follow the two actual bays.
    bool rope = p.x > 0;
    float bx = p.x - (rope ? 12.38 : -11.335);
    float w = rope ? 1.30 : 1.78;
    if (north && abs(bx) < w+.28 && p.y > .87 && p.y < 2.87)
    {
        float rise = rope ? .348 : .435;
        float radius = (w*w+rise*rise)/(2*rise);
        float spring = 2.535-rise;
        float height = p.y-2.535+radius;
        float2 off = float2(bx,height);
        float curve = length(off)-radius;
        float jamb = abs(bx)-w;
        float throat = max(max(curve,jamb),.97-p.y);
        float aa = max(.0015,max(pixel.x,pixel.y));
        float mask = 1-smoothstep(-aa,aa,throat);
        float radial = atan2(bx,height)/atan2(w,radius-rise);
        float fan = radial*(rope ? 8.5 : 11.5)+.5;
        float tapered = min(frac(fan),1-frac(fan))*.161;
        float fanJoint = 1-smoothstep(.003-aa,.003+aa,tapered);
        float archEdge = max(max(-curve,curve-.236),abs(radial)*w-w);
        float brick = 1-smoothstep(-aa,aa,archEdge);
        float sector = C7Hash(float2(floor(fan),rope ? 3.23 : 8.16));
        // The warmer loading end retains bare red brick. Limewash on the
        // colder pin rail has crept over the arch but not the mortar.
        float3 faceTint = rope ? float3(.205,.18,.141) : float3(.207,.109,.067);
        float3 reveal = faceTint*(.58+.44*sector+.32*brush+.23*grit+.23*wash);
        reveal *= 1-.60*fanJoint-.26*C7Rule(curve-.225,.008,aa);
        reveal *= 1+.37*C7Rule(curve-.024,.012,aa);
        float3 plaster = (rope ? float3(.328,.277,.193) : float3(.30,.254,.18))
                    * (.66+.34*wash+.20*patch+.16*brush+.18*grit);
        // Worn skim near the sill reveals only patches of the earlier bond.
        float erosion = saturate(.74+.17*wash+.16*seed+.21*brush+.21*streak-.39*scar);
        float lip = 1-.73*exp2(-abs(throat)*15)-.25*exp2(-abs(throat+.017)*100);
        plaster = lerp(base,plaster,.16+.84*smoothstep(.82,1.14,erosion));
        base = lerp(lerp(base,reveal,brick),plaster*lip,mask);
        float rim = C7Rule(throat-.033,.008,aa);
        base *= 1 + rim*.38 - .67*C7Rule(throat-.004,.007,aa);
        gloss = lerp(gloss,.147+.047*patch,saturate(mask+brick));
        normal = normalize(lerp(normal,face,saturate(mask*.84+brick))
                + half3(.075*(brush-.5),.14*grit+.136*rim,0));
    }

}

// Project a soft silhouette from the hanging line under the work lamp. Its
// shadow length grows with the drop; do not paste the coil onto the wall.
float C7Hank(float2 p, float peg, float drop)
{
    float2 lamp = float2(13.11,2.67);
    float2 samplePoint = lamp + (p-lamp)*.74;
    float h = (2.10-samplePoint.y)/(drop+.036);
    float x = abs(samplePoint.x-peg);
    float radius = (.092+.044*h-.041*exp2(-80*(h-.17)*(h-.17))) * sqrt(saturate(4*h*(1-h)));
    float blur = .039 + .057*saturate(h);
    return exp2(-pow(abs(x-radius)/blur,2)) * smoothstep(-.10,.04,h)*(1-smoothstep(.94,1.08,h));
}

// Soft contact occlusion for the existing brackets, pipe returns and rope rail.
// Evaluate after the light probe so that the joints also stay in the shadow.
float C7WallShade(float3 p)
{
    float x = p.x, y = p.y;
    float beam = min(min(min(abs(x+13.55),abs(x+9.12)), min(abs(x+4.39),abs(x-2.60))),
                                min(abs(x-10.70),abs(x-14.06)));
    float occlusion = .38*exp2(-beam*6.5)+.28*exp2(-max(beam-.08,0)*20);
    if (p.z>0)
    {
        occlusion += .53*exp2(-abs(y-2.906)*11);
        float2 box = abs(p.xy-float2(12.81,2.019))-float2(.87,.108);
        occlusion += .55*exp2(-length(max(box,0))*15);
        if (x > 11.28 && x < 13.88 && y < 2.1)
        {
            float shadows = C7Hank(p.xy,12.14,1.08) + C7Hank(p.xy,12.82,.80)
                          + C7Hank(p.xy,13.16,.605);
            occlusion += .58*saturate(shadows);
        }
        float2 packing = abs(p.xy-float2(13.29,.17))-float2(.51,.31);
        occlusion += .64*exp2(-length(max(packing,0))*6);
    }
    else
    {
        // The back of the moon flat, laid on the south timber rail.
        float2 panel = abs(p.xy-float2(6.635,1.328))-float2(1.344,.696);
        occlusion += .70*exp2(-length(max(panel,0))*11);
        float2 remnant = abs(p.xy-float2(7.386,.911))-float2(1.322,.253);
        occlusion += .47*exp2(-length(max(remnant,0))*11);
        float run = (1-smoothstep(12.45,12.97,abs(x)))*exp2(-abs(y-3.01)*9);
        float pipe = (1-smoothstep(11.62,12.42,abs(x)))*smoothstep(3.17,3.57,abs(x))*exp2(-abs(y-2.72)*10);
        float u = x-.222*(1-smoothstep(1.97,2.15,y))-.071;
        float drop = min(min(abs(u+2.46),abs(u-4.53)),abs(u-11.61));
        occlusion += .59*run + .39*pipe + .48*exp2(-drop*10)*smoothstep(1.19,1.51,y)*(1-smoothstep(3.02,3.14,y));
    }
    float top = .30*exp2(-abs(y-3.5)*4.15);
    return 1 - min(.84,occlusion + top);
}

#endif
