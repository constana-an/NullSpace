                // Fourth-floor gallery: a cool sky wash reaches the floor and the opposite
                // dado from four north-facing openings. Never draw a hard sunbeam against
                // the baked sun. The bounds come from Level_C4_School's G4 and 401.
                if (_NS21Gallery > .5 && input.id.y < .5 && abs(input.positionWS.y - 13.75) < 1.80)
                {
                    float3 pos21 = input.positionWS;
                    float high21 = pos21.y - 12.0;
                    if (pos21.z > 4.43 && pos21.z < 7.56 && pos21.x > -4.03 && pos21.x < 29.53)
                    {
                        float north21 = saturate((pos21.z - 4.5) / 3.0);
                        float bay21 = abs(pos21.x - 8.5 * floor(pos21.x / 8.5 + .5));
                        float span21 = 1 - smoothstep(2.1, 4.22, bay21);
                        float floor21 = saturate(nW.y) * (1 - smoothstep(.10, .20, high21));
                        float wall21 = saturate(nW.z) * (1 - smoothstep(4.72, 5.1, pos21.z));
                        float bounce21 = floor21 * (.10 + .64 * north21) + wall21 * .34;
                        float edge21 = floor21 * (.36 * (1 - smoothstep(0.0, .35, pos21.z - 4.5))
                                     + .19 * smoothstep(7.0, 7.5, pos21.z))
                                     + wall21 * .24 * (1 - smoothstep(0.0, .52, high21));
                        lit *= 1.0 + half3(.75, .89, 1.0) * span21 * bounce21 - edge21;
                    }
                    else if (abs(pos21.x) < 4.01 && abs(pos21.z) < 4.03)
                    {
                        // Window over the lab passage; contact shadow under the specimen case.
                        float north21 = smoothstep(.30, 4.0, pos21.z);
                        float span21 = 1 - smoothstep(.62, 2.10, abs(pos21.x - 2.0));
                        float floor21 = saturate(nW.y) * (1 - smoothstep(.09, .18, high21));
                        float wall21 = saturate(-nW.x) * smoothstep(3.72, 3.90, pos21.x);
                        float foot21 = (1 - smoothstep(.04, .35, high21)) * wall21;
                        float case21 = (1 - smoothstep(.10, .64, abs(pos21.x - 3.53)))
                                     * (1 - smoothstep(1.27, 1.70, abs(pos21.z + 1.875)));
                        lit *= 1.0 + half3(.73, .92, 1.0) * north21 * (.84 * span21 * floor21 + .26 * wall21)
                               - .32 * (foot21 + case21 * floor21);
                    }
                }
