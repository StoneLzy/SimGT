#pragma once
// The original desktop chart is an authored data texture, not an online
// map. One background draw plus native output UI, shared race configuration.
namespace chart {
#include "atlas_data.h"
bool open=false,ready=false,regional=false,fromPlanning=false,fromCup=false;
int area=5,focus=0,kind=0;
int recent[10]{};
float age=0,clock=0;
vec4 view(11,0,5.68f,5.91f),start=view,target(11,-1.5f,5.03f,5.18f),sheet(138,35.6f,14,0);
vec2 light(960,540);
GLuint world=0,coast=0,eifel=0,cards=0,shaderID=0;
const int events[]={grid::Sprint,grid::Trial,grid::Endurance,grid::Free,grid::Cup};
const char* eventsText[]={"冲刺赛","计时挑战","耐力赛","自由模式","巡回锦标赛"};
const char* regions[]={"北美洲","欧洲","亚洲","南美洲","非洲","大洋洲"};
const char* english[]={"NORTH AMERICA","EUROPE","ASIA","SOUTH AMERICA","AFRICA","OCEANIA"};
const vec2 continentLabels[]={{405,245},{892,127},{1381,245},{608,573},{1016,529},{1651,564}};
const char* fs=R"glsl(
in vec2 uv;out vec4 color;
uniform sampler2D World,Detail,Eifel;uniform vec4 Chart,Print,Sheet,Beacon;uniform float Layout;
float hash21(vec2 p){vec3 q=fract(p.xyx*.1031);q+=dot(q,q.yzx+33.33);return fract((q.x+q.y)*q.z);}
float grid(vec2 p,vec2 scale,float pitch,float weight){vec2 g=abs(fract(p/pitch+.5)-.5)*pitch*scale;return 1.-smoothstep(0.,weight,min(g.x,g.y));}
void main(){
 vec2 screen=(vec2(uv.x,1.-uv.y)-.5)*Print.xy,locationPx=screen+vec2(960.,540.);
 vec2 p=Chart.xy+screen*vec2(1,-1)/Chart.zw,coords=p/vec2(360,180)+.5;
 vec4 geo=texture(World,coords);vec2 tile=(p-Sheet.xy)/Sheet.z;
 float sharp=(1.-smoothstep(.395,.49,max(abs(tile.x),abs(tile.y))))*Print.z;
 vec2 region=clamp(tile+.5,.003,.997)*vec2(.5,1)+vec2(Sheet.w*.5,0);
 geo=mix(geo,texture(Detail,region),sharp*step(Sheet.w,1.5));
 float edge=min(180.-abs(p.x),88.-abs(p.y)),land=smoothstep(.15,.88,geo.r),relief=(geo.g-.494)*mix(1.40,1.03,Print.z),shore=pow(max(0.,geo.b),1.5);
 vec2 v=(locationPx-Beacon.xy)/vec2(347,292);float beam=exp2(-dot(v,v)*1.27)*Beacon.z;
 vec2 l=(locationPx-vec2(964,290))/vec2(1460,718);float sky=clamp(1.21-dot(l,l),0.,1.),cloud=sin(p.x*.097+p.y*.063+.064*Print.w)*.028+sin(p.y*.31-p.x*.14)*.019;
 vec3 sea=mix(vec3(.018,.044,.091),vec3(.061,.152,.236),sky+cloud),rock=vec3(.154,.267,.348)+vec3(.066,.102,.136)*sky;
 rock+=relief*vec3(.225,.262,.295)+vec3(.068,.122,.128)*beam;
 vec3 c=mix(sea,rock,land)+vec3(.116,.246,.285)*shore*(.64+beam*.72)+vec3(.18,.232,.243)*4.*land*(1.-land)+vec3(.014,.041,.061)*beam;
 float night=geo.a*(.92+.08*sin(p.x*7.+p.y*4.+Print.w*1.68));c+=vec3(1,.654,.238)*night*(.87+.19*beam);
 float major=mix(grid(p,Chart.zw,20.,.91),grid(p,Chart.zw,2.,.89),Print.z),minor=mix(grid(p,Chart.zw,5.,.65),grid(p,Chart.zw,.5,.64),Print.z);
 c+=vec3(.65,.86,1)*(.038*major+.013*minor)*(1.-land*.5);
 if(Sheet.w>1.5){
   vec2 e=tile*vec2(.6363636,1);vec4 map=texture(Eifel,clamp(e+.5,0.,1.));float k=smoothstep(340.,4420.,Chart.z),frame=1.-smoothstep(.406,.5,max(abs(e.x),abs(e.y)));
   vec3 col=vec3(.125,.213,.285)+sky*.029+.051*beam+vec3(.118,.205,.216)*(map.a-.49)*frame;
   col+=.041*grid(e,vec2(772),.1,.9);float all=max(max(map.r,map.g),map.b),a=Layout<.5?map.r:Layout<1.5?map.g:map.b;
   col=mix(col,vec3(.49,.61,.69),.7*smoothstep(.56,.85,all));col=mix(col,vec3(.063,.1,.153),.66*smoothstep(.29,.58,a));col=mix(col,vec3(.99,.945,.801),smoothstep(.53,.79,a));c=mix(c,col,k);
 }
 vec2 q=screen/vec2(1260,827);c=mix(sea*.25,c,smoothstep(0.,12.,edge))*(1.-.245*clamp(dot(q,q),0.,1.));c*=1.-.47*smoothstep(323.,546.,abs(screen.y));
 c+=.009*(hash21(floor(gl_FragCoord.xy))-.5);
 color=vec4(clamp(c,0.,1.)*Beacon.w,1.);
})glsl";
int groupOf(int c){for(int i=0;i<10;++i)for(int j=0;j<groups[i].count;++j)if(groups[i].ids[j]==c)return i;return 5;}
int course(){return recent[area];}
int event(){return events[kind];}
void loadNames(){for(auto &g:groups)hud::nameGlyphs(g.country);for(auto n:cities)hud::nameGlyphs(n);for(auto n:regions)hud::nameGlyphs(n);for(auto n:eventsText)hud::nameGlyphs(n);}
bool load(const unsigned char*w,int wn,const unsigned char*c,int cn,const unsigned char*e,int en,const unsigned char*a,int an){
 if(ready)return true;glActiveTexture(GL_TEXTURE0);
 if(!harbour::png(world,w,wn,4096,2048,true)||!harbour::png(coast,c,cn,3072,1536,true)||!harbour::png(eifel,e,en,2000,2000,true)||!harbour::png(cards,a,an,1024,576,false))return false;
 shaderID=program(shader::screen,fs);ready=shaderID&&glGetError()==GL_NO_ERROR;loadNames();return ready;
}
void release(){for(GLuint t:{world,coast,eifel,cards})if(t)glDeleteTextures(1,&t);if(shaderID)glDeleteProgram(shaderID);world=coast=eifel=cards=shaderID=0;ready=false;}
vec2 location(int id){return regional&&id>=13?eifelPins[id-13]:coordinates[id];}
vec2 geographic(int index){if(regional)return location(groups[area].ids[index]);vec2 sum(0);const auto &g=groups[index];for(int j=0;j<g.count;++j)sum+=coordinates[g.ids[j]];return sum/float(g.count);}
vec2 point(vec2 pos){return vec2(960+(pos.x-view.x)*view.z,540-(pos.y-view.y)*view.w);}
void worldView(){regional=false;focus=area;start=view;target={11,-1.5f,5.03f,5.18f};age=0;}
void begin(int c,int currentKind){for(int i=0;i<10;++i)recent[i]=groups[i].ids[0];area=groupOf(c);recent[area]=c;view={11,0,5.68f,5.91f};kind=0;for(int j=0;j<5;++j)if(events[j]==currentKind)kind=j;open=true;fromPlanning=fromCup=false;worldView();}
void regionView(){const auto&g=groups[area];regional=true;focus=0;for(int j=0;j<g.count;++j)if(g.ids[j]==recent[area])focus=j;start=view;bool japan=area==5;sheet=japan?vec4(138,35.6f,14,0):vec4(10.4f,45,15,1);
 vec2 center=japan?vec2(138.1f,35.50f):vec2(10.52f,45);float sy=japan?218:229;target={center.x,center.y-126/sy,sy*cosf(radians(center.y)),sy};
 if(area==9){sheet={6.9618f,50.3541f,.09f,2};target={sheet.x,sheet.y-.0155f,5460,8580};}age=0;}
int count(){return regional?groups[area].count:10;}
vec2 label(int i){return regional?localLabels[groups[area].ids[i]]:groups[i].label;}
void select(int next){if(next<0||next>=count())return;focus=next;if(regional)recent[area]=groups[area].ids[focus];else area=focus;}
void navigate(int horizontal,int vertical){if(regional&&horizontal){select((focus+horizontal+count())%count());return;}float best=1e9;int next=focus;
 for(int i=0;i<count();++i){if(i==focus)continue;vec2 d=label(i)-label(focus);float along=d.x*horizontal+d.y*vertical,across=fabsf(d.x*vertical+d.y*horizontal);if(along<1)continue;float score=along+1.25f*across+std::max(0.f,across-130)*1.8f;if(score<best){best=score;next=i;}}select(next);}
void draw(float dt,bool beforeHud,int filterMode){
 dt=clamp(dt,0.f,.062f);age+=dt;clock+=dt;float f=harbour::smooth(age/.694f),z=expf(mix(logf(start.z),logf(target.z),f));float k=fabsf(start.z-target.z)<.03f?f:clamp((1/start.z-1/z)/(1/start.z-1/target.z),0.f,1.f);view=mix(start,target,k);view.z=z;view.w=expf(mix(logf(start.w),logf(target.w),f));if(f>=1)view=target;light=mix(light,point(geographic(focus)),1-expf(-dt*12));
 if(!ready)return;
 batches=triangles=0;glBindFramebuffer(GL_FRAMEBUFFER,framebuffer);glViewport(0,0,width,height);glDisable(GL_DEPTH_TEST);glDepthMask(GL_FALSE);glBindVertexArray(vao);glUseProgram(shaderID);
 const GLuint textures[]={world,coast,eifel};const char* samplers[]={"World","Detail","Eifel"};for(int unit=0;unit<3;++unit){glActiveTexture(GL_TEXTURE0+unit);glBindTexture(GL_TEXTURE_2D,textures[unit]);set(shaderID,samplers[unit],unit);}
 auto u=[&](const char*n,vec4 v){glUniform4fv(glGetUniformLocation(shaderID,n),1,value_ptr(v));};u("Chart",view);u("Print",{1920,1080,harbour::smooth((view.z-12)/26),clock});u("Sheet",sheet);u("Beacon",{light.x,light.y,1,1});set(shaderID,"Layout",float(course()-13));glDrawArrays(GL_TRIANGLES,0,3);
 glDepthMask(GL_TRUE);glBindFramebuffer(GL_FRAMEBUFFER,output);glViewport(0,0,screen.width,screen.height);glActiveTexture(GL_TEXTURE0);glBindTexture(GL_TEXTURE_2D,::scene);glBindVertexArray(vao);glUseProgram(resolveProgram);set(resolveProgram,"pixel",vec2(1.f/width,1.f/height));set(resolveProgram,"fade",-1.f);set(resolveProgram,"filterMode",filterMode);glDrawArrays(GL_TRIANGLES,0,3);
 if(beforeHud)return;
 using namespace hud;const vec4 dark(.021,.056,.095,.94),muted(.63,.77,.85,1),amber(1,.80,.48,1);
 harbour::gradient(0,0,1280,150,vec4(.004,.014,.028,.9),vec4(0));harbour::gradient(0,421,1280,299,vec4(0),vec4(.007,.023,.042,.98));
 text("SimGT NX   /   赛事中心",42,41,20,white,Headline);right("↑ ↓ ← →  选择     A  进入     B  返回",1238,40,19,ice);
 text(regional?"WORLD CIRCUITS   /   REGIONAL MAP":"WORLD CIRCUITS",49,77,17,muted);
 text(regional?(area==9?"纽博格林":groups[area].country):"世界赛道",48,116,34,white,Medium);
 if(!regional)for(int i=0;i<6;++i){vec2 pos=continentLabels[i]*2.f/3.f;text(english[i],pos.x-30,pos.y,13,vec4(.59,.76,.86,.69));text(regions[i],pos.x-30,pos.y+18,14,vec4(.67,.79,.87,.7));}
 for(int i=0;i<count();++i){bool selected=focus==i;vec2 at=label(i)*2.f/3.f,pin=point(geographic(i))*2.f/3.f;const auto&g=groups[regional?area:i];
   auto color=selected?amber:vec4(.75,.85,.95,.86);if(pin.x>=0&&pin.x<1280&&pin.y>=0&&pin.y<570){line(pin,at,selected?2.f:1.f,vec4(color.r,color.g,color.b,.7));harbour::disk(pin.x,pin.y,selected?9.f:5.f,color);harbour::disk(pin.x,pin.y,selected?4.5f:2.5f,dark);}
   const char* title=regional?circuits[g.ids[i]].info.title:g.count>1?g.country:circuits[g.ids[0]].info.title;char s[96];if(!regional&&g.count>1){snprintf(s,sizeof s,"%s  ·  %d",title,g.count);title=s;}
   float w=std::max(115.f,measure(title,19,Medium)+29);rect(at.x-w*.5f,at.y-17,w,34,selected?vec4(.90f,.94,.97,1):dark);center(title,at.x,at.y+7,19,selected?vec4(.02,.06,.1,1):color,Medium);
 }
 const int c=course();char desc[128],n[48];snprintf(desc,sizeof desc,"%s   ·   %s",regions[groups[area].continent],cities[c]);snprintf(n,sizeof n,"%d.%03d km",circuits[c].metres/1000,circuits[c].metres%1000);
 rect(44,514,1192,92,dark);
 float cu=c%4*.25f,v=1.f-c/4*.25f;quad({54,520},{192,520},{192,598},{54,598},white,{cu,v},{cu+.25f,v-.25f},997.f);
 text(desc,211,544,19,muted);text(circuits[c].info.title,209,587,32,white,Medium);right(n,1212,587,24,amber,Headline);
 float x=45;for(int i=0;i<5;++i){rect(x,617,231,51,i==kind?vec4(.93,.96,.99,1):vec4(.035,.095,.13,.96));center(eventsText[i],x+115,650,23,i==kind?vec4(.03,.07,.11,1):ice,Medium);x+=240;}
 text(!regional&&groups[area].count>1?"L/R 赛事类型    Y 锦标赛    A 展开地区":"L/R 赛事类型    Y 锦标赛    A 比赛设定",51,700,18,ice);
 glUseProgram(hudProgram);glActiveTexture(GL_TEXTURE2);glBindTexture(GL_TEXTURE_2D,cards);set(hudProgram,"homeIcons",2);glActiveTexture(GL_TEXTURE0);flush();
}
}
