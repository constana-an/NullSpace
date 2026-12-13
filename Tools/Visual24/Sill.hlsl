            float _V24Sill, _V24Guest;

            // World-space pools on fixed rooms only. Avoid shutters, ice, emissive
            // fixtures and the two puzzle light stands. No light at locked UP_03.
            half3 SillBounce(half3 c, float3 p, half3 pigment)
            {
                float2 q;
                half3 tint;
                if (abs(p.x - 35) < 2.5 && abs(p.z) < 1.36 && abs(p.y) < 2.45)
                {
                    // HALL_01, the doorway back to the snowy yard.
                    q = float2(p.x - 35, p.z);
                    tint = half3(.115,.185,.295);
                }
                else if (abs(p.x - 5) < 2.5 && abs(p.z - 60) < 1.5 && abs(p.y - 2.5) < 2.45)
                {
                    q = float2(5 - p.x, p.z - 60);
                    p.y -= 2.5;
                    tint = half3(.28,.14,.056) * _V24Guest;
                }
                else if (abs(p.x + 44) < 2.5 && abs(p.z - 60) < 1.5 && abs(p.y - 2.5) < 2.45)
                {
                    q = float2(p.x + 44, p.z - 60);
                    p.y -= 2.5;
                    tint = half3(.17,.105,.064) * _V24Guest;
                }
                else return c;

                float falloff = 1 - smoothstep(.05,2.37,q.x);
                float mask = smoothstep(-.15,.04,q.x);
                float across = abs(q.y + .105*q.x);
                float footprint = 1 - smoothstep(.91-.14*q.x,1.08+.11*q.x,across);
                float pool = mask * footprint * falloff * (1-smoothstep(.04,.29,abs(p.y)));
                float frame = (1-smoothstep(.055,.38,abs(q.x))) *
                    (1-smoothstep(.045,.31,abs(abs(q.y)-1.12))) *
                    (1-smoothstep(1.35,2.35,abs(p.y)));
                return c + tint * (pigment+.055h) * (pool + .49*frame);
            }
