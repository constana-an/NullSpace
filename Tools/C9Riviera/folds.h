// Lower terraces crossing the feet of the cliffs, broken by ravines.
void escarpment(){
 seed=53902;
 for(int i=0;i<26;i++){
  float x=98+i*3.56f;
  float z=112.5f+4.47f*cosf(x*.18f)+3.31f*sinf(x*.437f);
  float top=14+7*cosf(x*.121f)+3.96*sinf(.338*x)+range(-1,1);
  for(int j=0;j<3;j++){
   float y=top+j*6.78f,z0=z+j*4.27f;
   V foot{x,-10,z0};
   crag(foot,range(3.47,7.13),range(3.95,6.91),y+9.3,tint(stone,range(.79,1.135)),10,7,.236);
   for(int k=0;k<4;k++){
    float shelf=y-range(1.69f,5.43f);
    V origin{x+range(-2.5,2.5),shelf,z0-range(2.57f,6.52f)};
    crag(origin-Y*range(2.57f,5.237f),range(2,4.19),range(2.47,3.53),range(3.23,4.74),tint(stone,range(.69,1.136)),8,3,.26);
    for(int l=0;l<3;l++)bush(origin+V{range(-1.3,1.3),.2,range(-1.52,1.1)},range(.56,1.84),range(.42,1.94),tint(grass,range(.51,1.11)),7);
   }
  }
  if(i%2==0){
   V p{x,top-.8f,z-4};
   crag(p-Y*9,5.76,4.7,8.79,stone,10,4,.12);
   if(i%6==2){
    box(p-Y*1.59,8.21,3.37,6.25,sand);
    villa(p,6.57,4.43,i%4?2:1,i,true,.196);
   }else{
    for(int k=-2;k<=2;k++)cypress(p+X*(k*1.135f)-Y*1.53,range(4,9),k==0&&i%4==0);
   }
  }
  // Stacks of fractured shelves cascade into the sea.
  for(int k=0;k<13;k++){
   V p{x+range(-2.31,2.4),-9,z+range(-12.31,-5.01)};
   float radius=range(.711,2.669);
   crag(p,radius,radius*1.46,radius*2.771+range(.33,3.93),tint(stone,range(.74,1.27)),8,3);
  }
 }
}
