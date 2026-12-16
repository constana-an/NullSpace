// Meshes are aligned to Route4.Coast. X runs across the street and Z towards the sea door.
#define GLASSHOUSE_LIBRARY
#include "canal.cpp"
#include "glasshouse.h"
#include "seabed.h"

int main(int argc,char **argv){
    if(argc!=4)return 1;
    samples=atoi(argv[2]);
    if(samples<1)return 2;
    auto part=[&](string name,void (*fn)()){
        if(string(argv[3])=="court"){if(name!="Mole"&&name!="SouthLight"&&name!="Wellhead"&&name!="Gable")return;}
        else if(argv[3]!=string("all") && name!=argv[3])return;
        faces.clear();lights.clear();tree.clear();ids.clear();seed=13097;
        fn();
        fprintf(stderr,"%s ",name.c_str());
        bake((string(argv[1])+"/"+name+".bin").c_str());
    };
    part("Mole",mole);
    part("Riva",riva);
    part("Pescheria",pescheria);
    part("Cereria",cereria);
    part("Sottoportico",sottoportico);
    part("Fondaco",fondaco);
    part("Rubble",rubble);
    part("Prow",prow);part("LeafTrim",leafTrim);part("Seaward",seaward);
    part("SouthLight",southLight);part("Wellhead",wellhead);part("Gable",gable);
}
