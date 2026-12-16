// Pull the old eastern end of the western ridge back from the watercourse.
// Keep its western profile, the shoreline below the slope and the open bay.
void north(bool open){
 for(auto &f:faces){
  if(f.mat.kind==DISTANT)continue;
  for(auto &p:f.q)if(p.x>143&&p.z>94)
   p.x=143+15.6f*tanhf((p.x-143)/15.6f);
  V n=(f.q[1]-f.q[0]).cross(f.q[3]-f.q[0]).unit();
  if(n.len()>.9f)f.n=n;
 }
 seed=76312;
 // Offset the two rock walls to form a saddle behind the first plate.
 for(int k=0;k<34;k++){
  float x=112+k*5.1f;
  float dx=fabsf(x-181);
  float lift=clamp((dx-(open?8:0))/(open?28:12),0.f,1.f);
  float h=11+lift*(39+10*sinf(x*.223)+7*sinf(x*.441))+range(-3,3);
  float z=185+6*sinf(x*.089);
  crag({x,-12,z+15},range(7,12),21,h+21,tint(stone,.84),12,8,.14);
  crag({x,-11,z},range(6,9),12,h+11,tint(stone,range(.84,1.06)),11,7,.18);
  for(int j=0;j<4;j++){
   float y=h*range(.38,.88),a=x+range(-3,3),b=z-range(7,17);
   crag({a,-10,b},range(4,7),range(4,9),y+10,tint(stone,range(.75,1.11)),9,6,.26);
   V p{a,y-.9f,b};
   bush(p,3.41,2.59,tint(grass,.79));
   if(r()<.66)cypress(p-Y*.71,range(4.21,9.9),r()<.39);
  }
 }
 // Carved ledges on the west bank. Root each trunk in its own shelf.
 for(int i=0;i<14;i++){
  float z=94+4.44f*i,x=167+1.71f*sinf(i*.91);
  float y=9+1.16f*i+4.19f*sinf(i*.73);
  crag({x-2,-10,z},6.41,6.72,y+10,stone,12,7);
  for(int j=0;j<4;j++){
   V p{x+range(1,4.1),y+range(-5,.2),z+range(-2.3,2.3)};
   crag({p.x,-10,p.z},2.64,3.24,p.y+10,tint(stone,range(.69,1.12)),9,6,.22);
   bush(p-Y*.22,1.74,1.61,tint(grass,range(.54,1.09)));
   if(j==1)cypress(p-Y*.69,range(5.39,10.79),i%3==1);
  }
 }
 for(int i=0;i<13;i++){
  float x=157+7.3*i,z=157+2.8f*cosf(i*1.53);
  float y=9.7+7.9f*cosf(.617*i)+2.39f*sinf(i*1.25);
  crag({x,-9,z},7.41,6.19,y+10,stone,10,6);
  box({x,y-1,z},8.3,4.4,7.61,sand);
  villa({x,y+1.15f,z},6.9,5.18,1+i%3,3+i,true,range(-.18,.18));
  for(int j=0;j<2;j++)cypress({x+3.38,y+.74f,z-2.5f+j*2.7f},range(5.7,11.9),j==0&&i%3==0);
 }
 // Leaning buttresses, alternating schist beds, pine and flowering scrub.
 for(int i=0;i<10;i++){
  float x=190.5f+i*4.42,z=159+2.5f*cosf(i*1.2),y=21+7.8f*cosf(i*.76f)+range(-1,2);
  crag({x,-11,z},6.73,7.54,y+10,stone,10,7,.16);
  for(int j=0;j<5;j++){
   V p{x+range(-2.4,2.4),y-range(.1,8.45),z-range(3,6.8)};
   crag({p.x,-9,p.z},3.5,2.91,p.y+9,tint(stone,range(.61,1.06)),9,7,.22);
   bush(p,2,1.84,tint(grass,range(.61,1.14)));
   if(j<2)cypress(p-Y*.71,range(4.7,10.1),j==0);
   for(int m=0;m<10;m++){
    V q=p+V{range(-1.17,1.17),range(.26,.62),range(-1.16,-.87)};
    bush(q,.37,.33,{i%3?0x62713b:0xcd4856,BRUSH},5);
   }
  }
 }
 // Smaller ribs catch the low sun on the sheared face above the cypresses.
 for(int i=0;i<14;i++){
  float z=103+4*i;
  for(int j=0;j<4;j++){
   float x=157+j*2.5f+range(-1.5,1.5);
   float height=43+7*sinf(i*.64f)-j*4.19+range(-3,3);
   V p{x,height,z+range(-2,2)};
   crag({x,-10,p.z},range(3.23,6),5.7,height+10,tint(stone,range(.78,1.14)),9,8,.23);
   if(j!=0)cypress(p-Y*1.42,range(5.7,9.8),j%2);
   for(int k=0;k<5;k++){
    V q=p+V{range(.9,3.09),range(-8,0),range(-2.3,2.3)};
    crag(q-Y*6,2.67,3.82,6,tint(stone,range(.84,1.13)),8,3,.23);
    bush(q,1.76,1.83,tint(grass,range(.47,1.12)));
   }
  }
 }
 // A small shrine defines the turn against the sky.
 V p{171,27.65,157};
 crag({171,-9,157},6.9,6.2,36.65,stone,11,7);
 box(p-Y*1.48,7.6,3.34,7.1,sand);
 tower(p,11.31);
 for(int j=0;j<5;j++)cypress(p+V{3.21,.07,-3.f+1.5f*j},range(6.2,9.27),j==4);
}
