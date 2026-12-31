#pragma once

// Float layout written by Weekend.Write. Entrant 0 owns the existing HUD,
// camera, input and audio. Opponents never displace the player when ranks change.
namespace grid {
constexpr int maxCars=8, stride=40;
constexpr int rank=36, finish=37, penalty=38, model=39;
constexpr int count=maxCars*stride, countdown=count+1, state=count+2, laps=count+3, finishers=count+4, track=count+5, pit=count+12, stops=pit+18, weather=stops+2*maxCars, command=weather+32, career=command+8, instruments=career+10, radar=instruments+54, mapPoints=25, school=radar+mapPoints*mapPoints, guide=school+8, hud=guide+stride+1;
enum Phase { Running, Scoring, Results };
enum Discipline { Free, Sprint, Trial, Endurance, Cup, Career };
}
