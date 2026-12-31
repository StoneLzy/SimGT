#pragma once
// Include inside hud. The desktop SGT3 file stores a gzip-compressed,
// bottom-up R8 SDF and one set of metrics shared by the two platforms.
enum Face { CN, Italic, Tall, Latin, Inter, Headline, Light, Medium, Instruments, Parade, Timing, DisplayCN, Grid };
struct Glyph {
    uint16_t face,code,u,v;
    uint8_t w,h;
    int8_t x,y;
    float advance;
};
static_assert(sizeof(Glyph)==16);
GLuint letters;
vector<Glyph> glyph;
vector<uint16_t> dictionary;
float baselines[13];
int em,margin,side;
bool outline=false;
bool fontBank(const unsigned char* pack,int length){
    if(!pack || length<=0)return false;
    const size_t cap=17*1024*1024;
    auto raw=std::make_unique<unsigned char[]>(cap);
    z_stream zip{};
    zip.next_in=const_cast<unsigned char*>(pack);zip.avail_in=length;
    zip.next_out=raw.get();zip.avail_out=cap;
    if(inflateInit2(&zip,MAX_WBITS+16)!=Z_OK)return false;
    int result=inflate(&zip,Z_FINISH);
    inflateEnd(&zip);
    if(result!=Z_STREAM_END || zip.total_out<70)return false;
    uint16_t header[9];memcpy(header,raw.get(),sizeof header);
    if(memcmp(header,"SGT3",4) || header[2]!=4096 || header[3]!=4096 || header[5]!=13 ||
       header[6]==0 || header[7] || header[4]!=56 || header[8]!=3)return false;
    side=header[2];em=header[4];margin=header[8];
    size_t count=header[6],start=70+count*sizeof(Glyph);
    if(start+size_t(side)*side!=zip.total_out)return false;
    memcpy(baselines,raw.get()+18,sizeof baselines);
    glyph.resize(count+1);
    memcpy(glyph.data()+1,raw.get()+70,count*sizeof(Glyph));
    dictionary.resize(13*65536);
    for(size_t i=1;i<=count;i++){
        const auto &g=glyph[i];
        if(g.face>=13 || g.u+g.w>side || g.v+g.h>side || !std::isfinite(g.advance))return false;
        dictionary[(int(g.face)<<16)+g.code]=uint16_t(i);
    }
    glGenTextures(1,&letters);glBindTexture(GL_TEXTURE_2D,letters);
    glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_MIN_FILTER,GL_LINEAR);
    glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_MAG_FILTER,GL_LINEAR);
    glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_WRAP_S,GL_CLAMP_TO_EDGE);
    glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_WRAP_T,GL_CLAMP_TO_EDGE);
    glTexImage2D(GL_TEXTURE_2D,0,GL_R8,side,side,0,GL_RED,GL_UNSIGNED_BYTE,raw.get()+start);
    glUseProgram(hudProgram);
    glUniform1i(glGetUniformLocation(hudProgram,"letters"),1);
    glUniform1i(glGetUniformLocation(hudProgram,"font"),0);
    return glGetError()==GL_NO_ERROR;
}
unsigned nextLetter(const char*& s){
    unsigned a=(unsigned char)*s++;
    if(a<128)return a;
    int n=a<194?0:a<224?1:a<240?2:a<=244?3:0;
    if(!n)return '?';
    unsigned code=a&((1u<<(6-n))-1);
    while(n--){
        unsigned q=(unsigned char)*s;
        if((q&192)!=128)return '?';
        code=(code<<6)|(q&63);++s;
    }
    return code>65535?'?':code;
}
const Glyph& letter(unsigned code,int face){
    auto index=dictionary[(face<<16)+code];
    if(!index)index=dictionary[((face==Headline || face==DisplayCN || face==Italic?Medium:CN)<<16)+code];
    if(!index){
#ifndef __SWITCH__
        if(getenv("NX_CHECK_TYPE")){fprintf(stderr,"Missing glyph U+%04X\n",code);abort();}
#endif
        index=dictionary['?'];
    }
    return glyph[index];
}
float measure(const char* s,float size,int face=Inter,float spacing=0){
    float length=0;
    while(*s)length+=size*letter(nextLetter(s),face).advance+spacing;
    return length;
}
void text(const char *s,float x,float y,float size,vec4 color,int face=Inter,float spacing=0){
    y=roundf(y);
    float scale=size/em;
    float range=(outline?-1.f:1.f)*2.f*margin*scale*screen.scale();
    while(*s){
        const auto& g=letter(nextLetter(s),face);
        if(g.w){
            float l=x+(g.x-margin)*scale,t=y+(g.y-margin)*scale;
            float r=l+(g.w+2*margin)*scale,b=t+(g.h+2*margin)*scale;
            vec2 tl(float(g.u-margin)/side,float(g.v+g.h+margin)/side);
            vec2 br(float(g.u+g.w+margin)/side,float(g.v-margin)/side);
            quad({l,t},{r,t},{r,b},{l,b},color,tl,br,range);
        }
        x+=g.advance*size+spacing;
    }
}
void right(const char* s,float x,float y,float size,vec4 c,int face=Inter){
    text(s,x-measure(s,size,face),y,size,c,face);
}
void center(const char* s,float x,float y,float size,vec4 c,int face=Inter){
    text(s,x-.5f*measure(s,size,face),y,size,c,face);
}
float fitSize(const char *s,float width,float size,int face=Inter){
    return std::min(size,width/std::max(.1f,measure(s,1,face)));
}
