"""Orange tapers beyond the divergence of the driving and service lanes.

All offsets are measured outward from the edge of the racing surface.
For the five short approaches, stationing ends two metres before the nose
of the physical divider. Leave the service lane and open approach intact.
"""
from pitgates import GATES

TAPER={'BH':(34.,1.43,3.32),'LS':(34.,1.42,1.88),'RB':(26.,1.43,3.37),
       'SP':(25.,1.43,3.41),'TC':(13.8,1.30,1.77)}


# Lowest pavement height under the eight corners of each 156 mm radius
# cone, relative to the local banked track frame, in millimetres. The
# outer pit apron has a separate mesh. PitCones.py checks the actual
# support and the closest point of the service centreline after export.
SUPPORT={'BH':(-22,-23,-23,-24,-25,-26,-28,-29,-30,-31,-31),
         'LS':(-7,-6,-6,-6,-7,-7,-7,-8,-8,-9,-10),
         'RB':(4,9,11,10,5,-26,-27,-29,-30,-31,-31),
         'SP':(-16,-17,-17,-18,-17,-19,-18,-20,-19,-21,-20),
         'TC':(-12,-12,-12,-12,-13,-13,-14,-14,-14,-15,-15)}


def cones(code,entry):
    for i in range(11):
        if code in TAPER:
            span,first,last=TAPER[code]
            end=GATES[code][0][1]-2.
            u=i*.1
            yield end-span*(1.-u),first+(last-first)*u*u*(3.-2.*u),(SUPPORT[code][i]-2)*.001
        else:
            yield (-706+i*1.79 if code=='PI' else entry+12+i*3.4),.48,.0
