// Reuse the original atlas pipeline and all aqueduct materials.
#define GLASSHOUSE_LIBRARY
#include "canal.cpp"
#include "glasshouse.h"
int main(int argc,char **argv){
    if(argc!=3)return 1;
    samples=atoi(argv[2]);if(samples<1)return 2;
    auto part=[&](const char *name,void (*fn)()){
        faces.clear();lights.clear();tree.clear();ids.clear();fn();
        fprintf(stderr,"%s ",name);bake((string(argv[1])+"/"+name+".bin").c_str());
    };
    part("Curl",spiral);part("FloodWalk",flood);part("EbbWalk",ebb);
    part("Prism",lampSea);part("LanternRoom",lampShore);
    part("MarkerWest",outerMark);part("MarkerMid",middleMark);
    part("Belvedere",belvedere);part("Loggia",loggia);part("Conjunction",matchRing);part("Windlass",windlass);
}
