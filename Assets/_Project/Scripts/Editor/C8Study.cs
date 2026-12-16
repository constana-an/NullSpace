using UnityEditor;
using UnityEngine;
using static UnityEngine.Mathf;

namespace NullSpace.EditorTools
{
    public sealed partial class C8P0aBuilder
    {
        // A single drawing on the scroll, also visible from the passage.
        // Paint the washes in the editor, not in every fragment of every frame.
        static Texture2D TowerScroll()
        {
            const int size=768;
            var wash=new byte[size*size];
            var rng=new System.Random(257);
            float Rand()=> (float)rng.NextDouble();
            void Mark(float x,float y,float radius,float ink)
            {
                int r=CeilToInt(radius);
                for(int v=Max(0,(int)y-r);v<=Min(size-1,(int)y+r);v++)
                for(int u=Max(0,(int)x-r);u<=Min(size-1,(int)x+r);u++)
                {
                    float d=Sqrt((u-x)*(u-x)+(v-y)*(v-y));
                    float a=Clamp01(radius+.45f-d)*ink;
                    int key=v*size+u;
                    wash[key]=(byte)Min(255,RoundToInt(wash[key]+a*(255-wash[key])));
                }
            }
            void Stroke(float x,float y,float u,float v,float width,float ink)
            {
                int steps=1+CeilToInt(Max(Abs(u-x),Abs(v-y)));
                for(int i=0;i<=steps;i++)
                {
                    float t=(float)i/steps;
                    Mark(Lerp(x,u,t),Lerp(y,v,t),width*(1-.61f*t),ink*(.43f+.57f*Rand()));
                }
            }
            // Layered wet ink breaks into dry strokes at each nearer ridge.
            for(int layer=0;layer<4;layer++)
            for(int x=45;x<723;x++)
            {
                float a=x/768f;
                float mountain=layer switch {
                    0=>397+217*Exp(-75*(a-.34f)*(a-.34f))+112*Exp(-80*(a-.82f)*(a-.82f)),
                    1=>323+164*Exp(-38*(a-.17f)*(a-.17f))+102*Exp(-49*(a-.8f)*(a-.8f)),
                    2=>215+178*Exp(-52*(a-.627f)*(a-.627f))+.08f*x,
                    _=>139+171*Exp(-32*(a-.136f)*(a-.136f)) };
                float h=mountain+57*(PerlinNoise(x*.027f,layer*4.71f)-.5f)
                    +31*(PerlinNoise(x*.071f,11+layer*4.1f)-.5f)+8*Rand();
                float dry=.47f+.35f*PerlinNoise(x*.079f,4.75f)+.16f*Rand();
                for(int j=0;j<168;j++)
                {
                    float t=j/168f;
                    float fade=(1-t)*(1-t)*(.26f+layer*.26f);
                    int y=RoundToInt(h)-j;
                    if(y<55) break;
                    int i=x+y*size;
                    float grain=.76f+.24f*Rand();
                    wash[i]=(byte)Max(wash[i],RoundToInt(239*dry*fade*grain));
                }
                if(Rand()<.32f) Stroke(x,h,x-16*Rand(),h-93*Rand(),.65f+Rand(),.095f+.049f*layer);
                if(layer==2 && Rand()<.38f) Mark(x,h+2,1+Rand()*6,.32f);
            }
            const float peak=477;
            Stroke(peak,382,peak,613,2,1);
            for(int i=0;i<7;i++)
            {
                float y=403+i*26,w=49-3.4f*i;
                for(int j=-2;j<=2;j++) Stroke(peak+j*w*.29f,y,peak+j*w*.29f,y+24,j%2==0?2:1,.77f);
                foreach(int side in new[]{-1,1})
                {
                    Stroke(peak,y+32,peak+side*w*.76f,y+18,7,.82f);
                    Stroke(peak,y+21,peak+side*w,y+22,4,.94f);
                    Stroke(peak+side*.66f*w,y+19,peak+side*w*1.12f,y+27,2.5f,.83f);
                }
            }
            // A wind-bent pine and two birds across the empty sky.
            Stroke(138,254,156,364,10,.83f);
            Stroke(156,364,221,452,6,.97f);
            for(int j=0;j<13;j++)
            {
                float v=329+j*9,x=149+Max(0,v-355)*.72f;
                float u=x+(j%2==0?1:-1)*(33+52*Rand()),y=v+19*Rand();
                Stroke(x,v,u,y,2.7f,.91f);
                for(int k=0;k<51;k++)
                {
                    var z=Rand()-.5f;
                    Mark(u+z*72,y+15*Rand()-33*z*z,1+4*Rand(),.44f);
                }
            }
            foreach(int x in new[]{529,571})
            {
                int y=x==529?653:632;
                Stroke(x,y,x+15,y+9,2,.85f);
                Stroke(x,y,x-13,y+4,2,.85f);
            }
            var tex=new Texture2D(size,size,TextureFormat.R8,true,true)
                { name="Tower in ink",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Trilinear,anisoLevel=4 };
            tex.SetPixelData(wash,0);
            tex.Apply(true,false);
            return tex;
        }

        void DressWritingDesk(Transform desk,MeshRenderer lining)
        {
            var shader=AssetDatabase.LoadAssetAtPath<Shader>("Assets/_Project/Art/GardenP5/Study.shader");
            if(!shader || ShaderUtil.ShaderHasError(shader)) throw new System.InvalidOperationException("Study shader");
            var lattice=art.Surface("GardenCraft").GetTexture("_GardenGrid");
            Material Finish(string label,int id)
            {
                var mat=new Material(shader) {name=label};
                mat.SetFloat("_Finish",id);
                if (P32Light && (id==6 || id==7)) mat.SetFloat("_P32Light",1);
                mat.SetTexture("_GardenGrid",lattice);
                return mat;
            }
            lining.sharedMaterial=Finish("Inner rebate",7);
            var wood=Finish("Oiled pear wood",1);
            var bronze=Finish("Burnished brass",2);
            var porcelain=Finish("Celadon crackle",3);
            var lantern=Finish("Pleated silk",4);
            foreach(var m in desk.GetComponentsInChildren<MeshRenderer>())
                m.sharedMaterial=m.sharedMaterial.name switch {
                    "timber"=>wood, "bronze"=>bronze, "blue"=>porcelain, "paper"=>lantern,
                    _=>m.sharedMaterial };
            var scroll=Finish("Ink on mulberry paper",5);
            scroll.SetTexture("_Wash",TowerScroll());
            Install(yard,Craft("Painted handscroll",j=>j.Handscroll()),new(21.55f,8.807f,20.444f),backdrop:true)
                .GetComponent<MeshRenderer>().sharedMaterial=scroll;
            Install(yard,Craft("Lamp fittings",j=>j.ShadeRibs()),new(21.103f,9.28f,21.44155f),backdrop:true)
                .GetComponent<MeshRenderer>().sharedMaterial=bronze;
            Install(yard,Craft("Study silk panels",j=>j.LightScreens()),new(23.4f,9.52f,22.205f),backdrop:true)
                .GetComponent<MeshRenderer>().sharedMaterial=Finish("Bamboo silk",8);
            Install(yard,Craft("Rear lattice",j=>j.RearScreen()),new(20.62f,9.52f,61.68f),backdrop:true);
            Install(yard,Craft("Study archivolt",j=>j.StudyRim()),new(23.4f,9.52f,22.02f),backdrop:true)
                .GetComponent<MeshRenderer>().sharedMaterial=Finish("Lacquer and gilt",6);
            if(P32Composition)
                Install(yard,Craft("H window bearing",j=>j.StudyBearing()),new(23.4f,8,22.24f),backdrop:true);
        }

        sealed partial class GardenJoinery
        {
            public void Handscroll()
            {
                // The poles and their shadows remain at the ends of the old mount.
                const int cols=40,rows=22;
                for(int j=0;j<=rows;j++)
                for(int k=0;k<=cols;k++)
                {
                    float u=(float)k/cols,v=(float)j/rows;
                    float x=(.5f-v)*.538f,z=(u-.5f)*.499f;
                    float curl=Pow(Abs(2*u-1),12);
                    float h=curl*.019f+.001f*Sin(39*u+2*v)+.0006f*Sin(59*v+u);
                    int a=points.Count,b=a-cols-1;
                    points.Add(new(x+.124f*z,h,z-.0628f*x));
                    grain.Add(new(u,v,0,0));
                    finishes.Add(Pearl);
                    if(j>0 && k>0) triangles.AddRange(new[]{b-1,a-1,b,b,a-1,a});
                }
            }

            public void ShadeRibs()
            {
                for(int i=0;i<8;i++)
                {
                    Vector3 At(float angle,float y)
                    {
                        float r=.1907f-.019f*y;
                        return new(r*Cos(angle),y,.712f*r*Sin(angle));
                    }
                    foreach(float y in new[]{-.231f,-.219f,-.182f,.181f,.216f,.23f})
                        Rod(At(i*PI/4,y),At((i+1)*PI/4,y),Abs(y)<.19f?.0021f:.004f,Brass);
                }
                foreach(float y in new[]{-.49f,-.435f,-.256f,.268f})
                    Turn(new(0,y,0),Vector3.up,Gold,.712f,new(-.006f,.153f),new(0,.163f),new(.005f,.158f));
            }

            // Timberwork behind the live return window. Stop inside the
            // jambs and never extend onto the path of the folded bridge.
            public void RearScreen()
            {
                Block(Vector3.zero,new(3.21f,2.67f,.033f),Teal);
                foreach(int side in Signs)
                {
                    Block(new(0,side*1.176f,-.046f),new(3.2f,.145f,.098f),Red);
                    Block(new(0,side*1.076f,-.065f),new(3.2f,.035f,.065f),Brass);
                    Block(new(1.46f*side,0,-.074f),new(.14f,2.65f,.11f),Red);
                    for(int j=0;j<5;j++)
                        Block(new(side*(.63f+j*.171f),0,-.051f),new(.044f,2.18f,.094f),Walnut);
                    for(int j=-2;j<=2;j++)
                        Block(new(side, .39f*j,-.051f),new(.87f,.053f,.095f),Walnut);
                }
                Hoop(new(0,0,-.058f),.556f,.064f,.091f,Brass);
                Hoop(new(0,0,-.062f),.478f,.052f,.077f,Red);
                Rosette(new(0,0,-.092f),Vector3.back,.377f,8);
            }

            public void LightScreens()
            {
                foreach(int s in Signs)
                    Block(new(s*2.154f,.006f,0),new(.994f,2.86f,.026f),Paper);
            }

            public void StudyBearing()
            {
                // Fixed architecture under the octagon, never a temporary
                // walking support. The leading edge remains below y=8.
                Block(new(0,-.105f,.021f),new(2.62f,.117f,.366f),Bed);
                Block(new(0,-.199f,.067f),new(2.52f,.074f,.392f),Dry);
                Block(new(0,-.279f,.001f),new(2.44f,.105f,.311f),Slate);
                foreach(int side in Signs)
                {
                    float x=side*1.47f;
                    // The limewashed outer side is rebated over a stone foot.
                    // Leave the entire arch opening, landing and deck clear.
                    Block(new(x,.07f,.086f),new(.353f,.596f,.282f),Bed);
                    Block(new(x,.393f,.103f),new(.371f,.06f,.244f),Cut);
                    Block(new(x,-.284f,.114f),new(.397f,.135f,.313f),Dry);
                    Block(new(x,-.443f,.063f),new(.362f,.18f,.267f),Slate);
                    Block(new(x,-.648f,-.018f),new(.329f,.231f,.235f),Bed);
                }
            }

            public void StudyRim()
            {
                // The spandrels close the gap between the angled head of
                // the window and the horizontal beam. Stay behind the frame.
                Block(new(0,1.678f,.197f),new(5.31f,.366f,.093f),Ebony);
                foreach(int s in Signs)
                {
                    for(int j=0;j<8;j++)
                    {
                        float x=.616f+.131f*j;
                        float low=2.168f-x;
                        Block(new(x*s,(low+1.6f)*.5f,.206f),new(.136f,1.6f-low,.074f),Walnut);
                    }
                    Block(new(s*1.583f,0,.206f),new(.247f,3.05f,.083f),Ebony);
                    foreach(float y in new[]{-1.427f,1.435f})
                    {
                        Block(new(s*2.147f,y,.126f),new(1.17f,.099f,.156f),Walnut);
                        Block(new(s*2.147f,y*.961f,.119f),new(1.17f,.013f,.118f),Bronze);
                    }
                    foreach(float x in new[]{1.689f,2.636f})
                        Block(new(x*s,0,.103f),new(.072f,2.918f,.103f),Walnut);
                }
                // Every moulding runs right to its mitres, with the horizontal
                // sill aligned to the opening. The inner rebate stays behind the lip.
                void Course(float apothem,float width,float depth,float z,Color32 finish)
                {
                    for(int i=0;i<8;i++)
                    {
                        int first=points.Count;
                        var rot=Quaternion.Euler(0,0,45*i);
                        foreach(int side in Signs)
                        foreach(var q in new[]{new Vector2(-.5f,.5f),new(-.5f,-.27f),new(-.39f,-.5f),
                            new(.39f,-.5f),new(.5f,-.27f),new(.5f,.5f)})
                        {
                            float r=apothem+q.x*width;
                            float y=side*r*Tan(PI/8);
                            points.Add(rot*new Vector3(r,y,z+depth*q.y));
                            grain.Add(new(y,r,q.x,q.y));
                            finishes.Add(finish);
                        }
                        for(int j=first;j<first+5;j++)
                            triangles.AddRange(new[]{j,j+6,j+1,j+1,j+6,j+7});
                    }
                }
                int start=points.Count;
                Course(1.526f,.194f,.358f,.128f,Ebony);
                // Carved corner gussets sit over the joints of the old lining.
                for(int k=0;k<8;k++)
                {
                    var q=Quaternion.Euler(0,0,22.5f+45*k);
                    // Shorter lower straps clear the player at ankle height.
                    float length=(k==5 || k==6) ? .214f : .364f;
                    Block(q*new Vector3(1.513f,0,-.036f),new(.143f,length,.044f),Walnut,q);
                    Block(q*new Vector3(1.456f,0,-.063f),new(.021f,length-.024f,.025f),Brass,q);
                    Rosette(q*new Vector3(1.493f,0,-.064f),Vector3.back,.041f,7);
                }
                foreach(int sign in Signs)
                {
                    // The plaster returns meet the slope below the mitre.
                    // They sit outside the 1.6 m path through the window.
                    Block(new(sign*1.376f,-1.236f,.248f),new(.352f,.548f,.119f),Walnut);
                    Block(new(sign*1.174f,-1.356f,.248f),new(.223f,.321f,.119f),Ebony);
                    Block(new(sign*1.378f,-1.334f,.148f),new(.287f,.038f,.114f),Brass);
                    Block(new(sign*1.29f,-1.448f,.108f),new(.547f,.124f,.18f),Teal);
                    Block(new(sign*.919f,-1.476f,.088f),new(.306f,.088f,.28f),Ebony);
                    Block(new(sign*.931f,-1.433f,.088f),new(.247f,.009f,.25f),Brass);
                }
                Course(1.452f,.032f,.061f,-.045f,Brass);
                Course(1.487f,.035f,.044f,-.046f,Walnut);
                Course(1.541f,.068f,.041f,-.052f,Teal);
                Course(1.583f,.011f,.064f,-.043f,Gold);
                Course(1.606f,.024f,.048f,-.046f,Walnut);
                // Bed the lower edge into the sill, below the travel plane.
                for(int j=start;j<points.Count;j++)
                {
                    Vector3 p=points[j];
                    if(p.y< -1.39f && Abs(p.x)<.73f)
                        points[j]=p-Vector3.up*.074f;
                }
                for(int i=0;i<8;i++)
                {
                    var rot=Quaternion.Euler(0,0,45*i);
                    foreach(int s in Signs)
                    for(int n=0;n<3;n++)
                        Band(rot*new Vector3(1.542f,s*(.488f+.048f*n),-.076f),Vector3.back,.009f,.009f,Gold);
                }
            }
        }
    }
}
