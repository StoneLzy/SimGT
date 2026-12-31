#include "../drive/resolution.h"
#include <cassert>

int main() {
    AdaptiveResolution a;
    for (int i=7;i<50;i++) assert(a.update(i,i-7,6000,false)==540);
    assert(a.update(50,43,6000,false)==720);
    assert(a.update(51,44,16000,false)==720); // Sample belongs to the old target.
    assert(a.update(57,50,10000,false)==720);
    assert(a.update(58,50,10000,false)==720); // Ignore repeats.
    assert(a.update(59,52,10000,false)==720); // Gap resets streak.
    assert(a.update(60,53,10000,false)==540);
    for (int i=61;i<200;i++) assert(a.update(i,i-7,6200,false)==540);
    for (int i=200;i<223;i++) assert(a.update(i,i-7,5900,false)==540);
    assert(a.update(223,216,5900,false)==720);
    assert(a.update(224,-1,-1,true)==540);
    for (int i=225;i<300;i++) assert(a.update(i,i-7,4000,true)==540);
    a.select(300,720);
    assert(a.update(310,303,10800,false)==540);
    a.select(400,720);
    for (int i=401;i<=424;i++) assert(a.update(i,-1,-1,false)==720);
    assert(a.update(425,-1,-1,false)==540);
    for (int i=426;i<600;i++) assert(a.update(i,i-20,5400,false)==540);
}
