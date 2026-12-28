"""AE86 cooling pack. Blender axes are across, forward and up in metres."""

from geometry import Part


def fit():
    # The two grilles sit at 2.03 and 1.96 m. Recess the core so the
    # original badge, slats, indicators and moving lamp buckets stay clear.
    p = Part('Shell Radiator', 'Bottom')
    p.box((0, 1.792, .450), (.763, .070, .440), 0x23272A)
    # Pressed end tanks and air guides close the diagonal view into the
    # wheel arches. Keep the upper shroud inside the gap between the pods.
    for s in (-1, 1):
        p.box((s*.352, 1.818, .437), (.053, .065, .395), 0x1B1E21)
        p.box((s*.377, 1.901, .424), (.014, .155, .278), 0x181C20)
        p.box((s*.363, 1.866, .610), (.016, .127, .114), 0x1A1D22)
    p.box((0, 1.868, .655), (.737, .126, .015), 0x1B1F22)
    p.box((0, 1.907, .254), (.764, .189, .027), 0x15181C)
    # Folded fin edges are geometry below the grille, not lines painted
    # over it. The closed backing survives simplification on all race LODs.
    for i in range(29):
        h = .288 + i*.012
        p.face([(-.327, 1.8275, h-.002), (-.327, 1.8315, h+.001),
                (.327, 1.8315, h+.001), (.327, 1.8275, h-.002)], 0x343A3D)
    for x in (-.216, .216):
        p.box((x, 1.836, .454), (.010, .008, .383), 0x23272B)
    return p.bake()
