#pragma once

// Only profiling and power tests sample clocks. Only power may request an APM profile.
namespace probes {
void start();
void powerPass(int pass);
void poll();
void beginDraw();
void endDraw();
void stop();
}
