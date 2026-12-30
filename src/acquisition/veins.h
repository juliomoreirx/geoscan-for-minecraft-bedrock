#pragma once
namespace veins {
// Only confirmed blocks from this terrain snapshot. Neighbours share a face.
int type(const std::string& name){
 static const char* kinds[]={"diamond","emerald","iron","coal","copper","gold","lapis","redstone","ancient","quartz"};
 if(!name.ends_with("_ore")&&name!="minecraft:ancient_debris")return -1;
 for(int i=0;i<10;i++)if(name.find(kinds[i])!=std::string::npos)return i;
 return -1;
}
struct Group {int kind;Pos anchor,nearest;double distance;int count;};
std::vector<Group> group(const Blocks& blocks,Pos pos){
 std::map<Pos,int> remaining;
 std::vector<Group> groups;
 auto distance=[&](Pos a){return std::hypot(a[0]+.5-pos[0]*.01,a[1]-pos[1]*.01,a[2]+.5-pos[2]*.01);};
 for(auto &[at,id]:blocks){
  if(distance(at)>40)continue;
  int k=type(id);if(k>=0)remaining.emplace(at,k);
 }
 while(!remaining.empty()){
  auto root=remaining.begin();Group g{root->second,root->first,root->first,41,0};
  std::vector<Pos> todo{root->first};remaining.erase(root);
  while(!todo.empty()){
   auto a=todo.back();todo.pop_back();g.count++;
   double d=distance(a);
   if(d<g.distance){g.nearest=a;g.distance=d;}
   for(int axis=0;axis<3;axis++)for(int sign:{-1,1}){
    auto next=a;next[axis]+=sign;
    auto b=remaining.find(next);
    if(b!=remaining.end()&&b->second==g.kind){todo.push_back(next);remaining.erase(b);}
   }
  }
  groups.push_back(g);
 }
 std::stable_sort(groups.begin(),groups.end(),[](auto& a,auto& b){return a.distance<b.distance;});
 if(groups.size()>64)groups.resize(64);
 return groups;
}
void report(const Blocks& blocks,Pos pos){
 for(auto& g:group(blocks,pos)){
  auto& a=g.anchor;auto& n=g.nearest;
  reportf("vein,%d,%d,%d,%d,%d,%d,%d,%d\n",g.kind,a[0],a[1],a[2],n[0],n[1],n[2],g.count);
 }
}
}
