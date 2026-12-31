#pragma once

// Only the explicit profiling run uses GL timer queries and read-only clock sampling.
namespace probes {
void start();
void poll();
void beginDraw();
void endDraw();
void stop();
}
