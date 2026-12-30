/* Guide Book 14 portable launcher, x64, Win32 (Unicode).
   The original WebView2 shell publishes its HTML from the per-user UI directory.
   Copy only the known map data, leaving the settings and WebView profile intact. */
typedef unsigned short W;
typedef unsigned int D;
typedef void *Handle;
typedef struct {D attrs,created[2],accessed[2],written[2],hi,lo;} FileInfo;
typedef struct {D cb,pad; W *reserved,*desktop,*title; D flags[8]; W show,count;
                void *extra; Handle input,output,error;} Startup;
typedef struct {Handle process,thread;D pid,tid;} Process;
extern D GetModuleFileNameW(Handle,W*,D);
extern W *GetCommandLineW(void);
extern int GetFileAttributesExW(const W*,int,FileInfo*);
extern int CopyFileW(const W*,const W*,int);
extern int SHGetFolderPathW(Handle,int,Handle,D,W*);
extern int SHCreateDirectoryExW(Handle,const W*,void*);
extern int MessageBoxW(Handle,const W*,const W*,D);
extern int CreateProcessW(const W*,W*,void*,void*,int,D,void*,const W*,Startup*,Process*);
extern int CloseHandle(Handle);
extern void ExitProcess(D) __attribute__((noreturn));
_Static_assert(sizeof(Startup)==104 && sizeof(Process)==24 && sizeof(FileInfo)==36,"x64 Win32");
static W src[260],dst[260],base[260],app[260],cmd[32768];
static Startup startup;
static Process child;
static const W files[] =
#include "maps.inc"
;
static void fail(const W *msg){
 MessageBoxW(0,msg,L"Guide Book 14",16);
 ExitProcess(1);
}
static D put(W *path,D start,const W *s) {
 while(*s){
  if(start>=259)fail(L"Путь слишком длинный. Распакуйте справочник ближе к корню диска.");
  path[start++]=*s++;
 }
 path[start]=0;
 return start;
}
static int copyMaps(void){
 int failed=0;
 D a=put(src,put(src,0,base),L"maps\\");
 if(SHGetFolderPathW(0,0x801c,0,0,dst)<0)return 0;
 D b=0;
 while(dst[b])b++;
 b=put(dst,b,L"\\ChemistrySS14\\UI\\maps");
 int rc=SHCreateDirectoryExW(0,dst,0);
 if(rc && rc!=183 && rc!=80)return 0;
 b=put(dst,b,L"\\");
 for(const W *name=files;*name;){
  FileInfo in,out;
  put(src,a,name);
  put(dst,b,name);
  while(*name++){}
  if(!GetFileAttributesExW(src,0,&in)){failed=1;continue;}
  if(GetFileAttributesExW(dst,0,&out) && out.hi==in.hi && out.lo==in.lo &&
     out.written[0]==in.written[0] && out.written[1]==in.written[1])continue;
  if(!CopyFileW(src,dst,0))failed=1;
 }
 return !failed;
}
void start(void){
 D n=GetModuleFileNameW(0,base,260);
 if(!n||n>=260)fail(L"Проверьте длину пути к справочнику.");
 while(n && base[n-1]!=92)n--;
 if(!n)fail(L"Не удалось определить папку справочника.");
 base[n]=0;
 if(!copyMaps())MessageBoxW(0,L"Не удалось подготовить все карты. Проверьте папку maps и свободное место в профиле Windows. Остальные разделы будут доступны.",L"Guide Book 14",48);
 put(app,put(app,0,base),L"app\\GuideBook14.exe");
 W *arg=GetCommandLineW();
 for(n=0;n<32767 && arg[n];n++)cmd[n]=arg[n];
 startup.cb=sizeof(Startup);
 if(!CreateProcessW(app,cmd,0,0,0,0,0,base,&startup,&child))
  fail(L"Не удалось открыть приложение. Распакуйте архив целиком вместе с папкой app.");
 CloseHandle(child.thread);
 CloseHandle(child.process);
 ExitProcess(0);
}
