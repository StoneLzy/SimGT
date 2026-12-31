#pragma once

// Only timed profiles sample hardware clocks. Manual play can opt in to a
// stock APM profile without timer queries or an auto-sleep override.
namespace probes {
void start(bool driving);
void powerPass(int pass);
void playPower(bool requested);
void adaptiveTiming(bool enabled);
void poll();
void beginDraw();
void endDraw();
void stop();
}
