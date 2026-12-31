#define GEOSCAN_ENGINE
#include "src/acquisition/locator.cpp"
#include "fauna/animals.cpp"
#include "src/acquisition/veins.h"
#include "src/acquisition/continuity.h"

// The background index sees every loaded column. discover() runs only rarely.
void adoptTerrain(const std::vector<Chunk>& found){
 if(found.empty())return;
 std::map<A,Chunk> unique;
 for(auto& c:found)unique[c.header]=c;
 chunks.clear();
 for(auto& item:unique)chunks.push_back(item.second);
}
void reportCoverage(Pos pos){
 std::set<std::pair<int,int>> present;
 for(auto& s:nearby(pos,48))present.insert({s.origin[0],s.origin[2]});
 auto wanted=columnsWithin(pos[0]*.01,pos[2]*.01,40);
 int have=0;
 for(auto& column:wanted)have+=int(present.count(column));
 reportf("coverage,%d,%d\n",have,int(wanted.size()));
}

// One local subscriber per module. A slow consumer never blocks the other.
struct Channel {
 HANDLE pipe;
 bool active=false;
 std::string prefix;
 Channel(const std::string& root,std::string module):prefix("GS2:"+module+":"){
  pipe=CreateNamedPipeA(("\\\\.\\pipe\\"+root+module).c_str(),
   PIPE_ACCESS_OUTBOUND|FILE_FLAG_FIRST_PIPE_INSTANCE,
   PIPE_TYPE_MESSAGE|PIPE_NOWAIT|PIPE_REJECT_REMOTE_CLIENTS,1,524288,0,200,nullptr);
 }
 bool poll(){
  if(!active)active=ConnectNamedPipe(pipe,nullptr)||GetLastError()==ERROR_PIPE_CONNECTED;
  return active;
 }
 ULONGLONG epoch=1,sampled=0,validated=0,indexTime=0;
 void send(std::string data){
  if(!active)return;
  while(!data.empty()&&data.back()=='\n')data.pop_back();
  std::replace(data.begin(),data.end(),'\n','|');
  if(data.size()>500000)data.clear();
  auto frame=prefix+std::to_string(sampled)+":"+std::to_string(epoch)+",0,"+std::to_string(validated)+","+std::to_string(indexTime)+":"+data+"\n";
  DWORD sent=0;
  if(!WriteFile(pipe,frame.data(),DWORD(frame.size()),&sent,nullptr)||sent!=frame.size()){
   DisconnectNamedPipe(pipe);active=false;
  }
 }
};
void reportFocus(Pos pos,const Blocks& blocks,std::set<Pos>& recent){
 std::set<Pos> listed;
 emitBlocks(pos,blocks,nullptr,&listed);
 for(auto it=recent.begin();it!=recent.end();){
  auto k=*it;
  if(std::hypot(k[0]+.5-pos[0]*.01,k[1]-pos[1]*.01,k[2]+.5-pos[2]*.01)>40){
   it=recent.erase(it);continue;
  }
  ++it;
  if(listed.count(k))continue;
  auto block=blocks.find(k);if(block==blocks.end())continue;
  int kind=veins::type(block->second);
  if(kind>=0)reportf("focus,%d,%d,%d,%d\n",kind,k[0],k[1],k[2]);
 }
 for(auto& k:listed)if(recent.size()<512)recent.insert(k);
}
int main(int argc,char **argv){
 if(argc!=2)return 1;
 DWORD pid=atoi(argv[1]),session=0;
 ProcessIdToSessionId(GetCurrentProcessId(),&session);
#ifdef GEOSCAN_PREVIEW
 auto root="GeoScanPreview1-"
#else
 auto root="GeoScan1-"
#endif
 +std::to_string(session)+"-"+std::to_string(pid)+"-";
 auto lock=CreateMutexA(nullptr,TRUE,("Local\\"+root).c_str());
 if(!lock||GetLastError()==ERROR_ALREADY_EXISTS)return 0;
 if(!openGame(pid))return 2;
 Channel radar(root,"radar"),fauna(root,"fauna");
 if(radar.pipe==INVALID_HANDLE_VALUE||fauna.pipe==INVALID_HANDLE_VALUE)return 3;
 Index idx;
 std::future<Index> pending;
 std::map<A,unsigned> tags;
 unsigned serial=0;
 int mode=0,jobMode=0,misses=0;
 ULONGLONG idle=GetTickCount64(),indexed=0,next=0,terrainAt=0;
 Pos cached{};
 Blocks blocks;
 // Remember positions only. A position must still exist in the current confirmed scan.
 std::set<Pos> recent;
 std::string terrain;
 ULONGLONG epoch=GetTickCount64(),jobEpoch=0;
 std::set<A> lastSections;
 bool haveYaw=false;float priorYaw=0;
 while(true){
  DWORD code;
  if(!GetExitCodeProcess(p,&code)||code!=STILL_ACTIVE)break;
  auto start=GetTickCount64();
  int plan=(radar.poll()?1:0)|(fauna.poll()?2:0);
  if(!plan){
   if(start-idle>3500)break;
   Sleep(50);continue;
  }
  idle=start;
  if(plan!=mode){
   // A module subscribing again is not a world change.
   recent.clear();
   if((plan&1)&&!(mode&1)){discover();previous.clear();terrain.clear();}
   mode=plan;next=indexed=0;idx={};tags.clear();misses=0;
  }
  auto now=GetTickCount64();
  if(pending.valid()&&pending.wait_for(std::chrono::seconds(0))==std::future_status::ready){
   auto ready=pending.get();
   if(jobMode==plan&&jobEpoch==epoch){
    if(radar.active)adoptTerrain(ready.terrain);
    idx=std::move(ready);indexed=now;next=now+(radar.active?1100:4000);
    std::erase_if(tags,[&](auto &pair){return !idx.animals.count(pair.first);});
   }
  }
  if(!pending.valid()&&now>=next){
   jobMode=plan;jobEpoch=epoch;pending=std::async(std::launch::async,indexAnimals,fauna.active,radar.active);
  }
  Pos pos{};float yaw=0,pitch=0;
  std::set<A> sections;
  auto checkTerrain=[&](){sections.clear();for(auto& s:nearby(pos,8))sections.insert(s.at);return !sections.empty();};
  bool direct=false,ok=false,camera=false;
  for(int k=0;k<4&&!camera;k++){
   if(k)Sleep(6);
   if(radar.active){
    direct=localpose::read(pos,yaw);ok=direct||position(pos);
    camera=direct||(ok&&angles(pos,yaw,pitch));
    ok=ok&&checkTerrain();
   }else{
    int count=0;
    for(auto addr:idx.local)if(pose(addr,pos,yaw))count++;
    camera=count==1;
    if(camera)for(auto &c:idx.terrain){
     int d[8];A sections;
     if(abs(c.x+8-pos[0]/100)<=24&&abs(c.z+8-pos[2]/100)<=24&&
        rd(c.header-456,d,32)&&bounds(d)&&d[0]==c.x&&d[2]==c.z&&
        rd(c.header,&sections,8)&&sections==c.sections){ok=true;break;}
    }
   }
  }
  if(direct&&haveYaw&&fabs(std::remainder(yaw-priorYaw,360.f))>80){
   Sleep(20);
   Pos check;float second;
   if(localpose::read(check,second)){pos=check;yaw=second;ok=checkTerrain();}
  }
  // No shared validated section means continuity is unknown, never a world ID.
  if(!ok||!camera||pos[1]<-6400||pos[1]>=32000)sections.clear();
  if(worldChanged(lastSections,sections)){
   ++epoch;recent.clear();terrain.clear();previous.clear();tags.clear();idx={};indexed=next=0;
  }
  // Keep the last confirmed set through failed reads.
  if(!sections.empty())lastSections=std::move(sections);
  radar.epoch=fauna.epoch=epoch;
  radar.sampled=fauna.sampled=fauna.validated=now;
  radar.indexTime=fauna.indexTime=indexed;
  haveYaw=camera&&ok;priorYaw=yaw;
  if(!ok||pos[1]<-6400||pos[1]>=32000){
   radar.send("");fauna.send("");terrain.clear();previous.clear();
   if(!misses){recent.clear();tags.clear();}
   if(++misses>=5){if(radar.active)discover();next=0;misses=0;}
  }else{
   misses=0;
   if(radar.active){
    output.clear();
    if(camera)reportf("angles,%.2f,%.2f\n",yaw,pitch);
    reportf("player,%.2f,%.2f,%.2f\n",pos[0]*.01,pos[1]*.01,pos[2]*.01);
    if(direct)deathpoint::report();

    if(terrain.empty()||abs(pos[0]-cached[0])>800||abs(pos[2]-cached[2])>800||now-terrainAt>=400){
     auto urgent=std::move(output);output.clear();
     blocks=scan(pos,160);
     veins::report(blocks,pos);reportCoverage(pos);terrain=std::move(output);output=std::move(urgent);
     terrainAt=now;cached=pos;
    }
    urgent::collect(idx.items);
    urgent::refresh(idx,idx.items);
    if(indexed&&GetTickCount64()-indexed<4000)loot::report(pos,idx.items);
    output+=terrain;
    reportFocus(pos,blocks,recent);
    radar.validated=terrainAt;
    radar.send(output);
   }
   if(fauna.active){
    output.clear();
    if(camera&&indexed&&now-indexed<8500)faunaReport(idx,pos,yaw,tags,serial);
    fauna.send(output);
   }
  }
  auto elapsed=GetTickCount64()-start;
  if(elapsed<120)Sleep(DWORD(120-elapsed));
 }
 CloseHandle(p);return 0;
}
