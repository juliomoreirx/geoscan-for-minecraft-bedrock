#pragma once
#include <cstdio>
#include <string>
#ifdef GEOSCAN_ENGINE
static std::string output;
template<typename... T> void reportf(const char *fmt,T... args){
 char line[512];
 int n=snprintf(line,sizeof line,fmt,args...);
 if(n>0 && n<int(sizeof line))output.append(line,n);
}
void reportLine(const char *s){output+=s;output+='\n';}
#else
#define reportf printf
#define reportLine puts
#endif
