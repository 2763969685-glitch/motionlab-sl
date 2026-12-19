"""Flight hardware, modular seating bay and a low-cost arctic skyline."""

import numpy as np
from rig import add

ENGINES = (
    ("prop_L2", -8.29, -0.21, 3.82, -1),
    ("prop_L1", -4.177, 0.08, 4.60, 1),
    ("prop_R1", 4.177, 0.08, 4.60, -1),
    ("prop_R2", 8.29, -0.21, 3.82, 1),
)


def build_exterior():
    # Glacial pass. A bright disk behind the approaching vertical fin
    # defines its silhouette even on a client without post-processing.
    g = "skybox"
    add(g, "box", (0, 0, -145), (414, 268, 1), "#849CAF", glow=0.89)
    add(g, "sphere", (0, 39, -133), (16, 16, 1), "#FFF0C8", glow=2.25)
    # Native SL silhouettes for the cloud shelf. Keep all three outside
    # the transport's longest excursion, on the far side of the mountains.
    add(g, "sphere", (-102, -81, -141), (319, 195, 2), "#97A9B8", (0, 0, -5), 0.91)
    add(g, "sphere", (108, -58, -139), (299, 159, 2), "#93A3B6", (0, 0, 8), 0.94)
    add(g, "sphere", (-36, -89, -137), (371, 153, 2), "#91A1B1", (0, 0, -1), 1.14)
    rng = np.random.default_rng(11250)
    for grp in ("snow_a", "snow_b"):
        for _ in range(2):
            add(
                grp,
                "box",
                (rng.uniform(-10, 10), rng.uniform(-4, 6), rng.uniform(-17, -0.5)),
                (0.015, 0.017, rng.uniform(0.12, 0.52)),
                "#C9E4FF",
                (20, 12, 0),
                1.1,
            )

    # Twin-fin escorts. The straight wing carries four pylons and
    # the raised tailplane passes above the separate nacelle intakes.
    for grp in ("escortL", "escortR"):
        add(grp, "sphere", (0, 0, 0), (1.008, 0.862, 5.45), "#51565B")
        add(grp, "sphere", (0, 0.306, -1.738), (0.624, 0.617, 1.28), "#141E26")
        add(grp, "box", (0, -0.114, 0.056), (7.88, 0.106, 0.795), "#41474B")
        add(grp, "box", (0, 0.32, 2.07), (3.25, 0.072, 0.599), "#353A3D")
        for s in (-1, 1):
            add(grp, "box", (1.23 * s, 0.645, 2.06), (0.066, 1.153, 0.405), "#3C4247", (19, 0, -4 * s))
            add(grp, "cylinder", (0.86 * s, 0.029, 0.421), (0.675, 2.112, 0.675), "#484F53", (90, 0, 0))
            add(grp, "cylinder", (0.86 * s, 0.029, -0.658), (0.528, 0.053, 0.528), "#090C10", (90, 0, 0))
            add(grp, "box", (1.675 * s, -0.246, -0.049), (0.132, 0.354, 0.508), "#30363A", (0, 0, 7 * s))
            add(grp, "box", (2.639 * s, -0.236, -0.076), (0.079, 0.297, 0.612), "#393B3F", (0, 0, 4 * s))

    # Transport. The broad lower fairing and gear bays sit farther aft
    # than the flight deck. Keep the radome tip fixed at (0, -.22, 8).
    g = "airlift"
    shell, plate = "#454C50", "#555D61"
    rubber, glass = "#090D11", "#091B2E"
    add(g, "sphere", (0, -0.13, -2.14), (3.07, 3.04, 10.29), shell)
    add(g, "cylinder", (0, -0.22, 1.94), (3.022, 7.52, 3.022), shell, (90, 0, 0))
    add(g, "sphere", (0, -0.22, 5.925), (3.06, 3.07, 3.856), plate)
    add(g, "sphere", (0, -0.22, 7.186), (1.32, 1.16, 1.628), rubber)
    # Raised seal around the composite radome and two stepped cheek rails.
    # Their edges continue to catch light on the final approach in the client.
    add(g, "cylinder", (0, -0.22, 7.808), (0.958, 0.056, 0.835), "#303640", (90, 0, 0))
    for side in (-1, 1):
        add(g, "box", (0.71 * side, -0.253, 7.58), (0.63, 0.045, 0.095), "#363B40", (2, side * 32, side * 2))
    add(g, "sphere", (0, -1.741, 3.622), (3.483, 1.087, 6.158), "#474D50")
    add(g, "sphere", (0, -0.261, 5.926), (3.165, 0.976, 3.814), "#32383B")
    add(g, "box", (0, -2.162, 5.48), (0.016, 0.286, 0.104), "#191F22", (9, 0, 0))

    # Swept fin, stabilizer, aerial and anti-collision beacon.
    add(g, "box", (0, 2.015, -5.85), (0.227, 4.64, 1.78), shell, (-23, 0, 0))
    add(g, "sphere", (0, 1.772, 4.17), (0.154, 2.608, 0.275), shell)
    add(g, "box", (0, 2.792, 4.171), (0.384, 0.024, 0.086), shell)
    add(g, "sphere", (0, 4.439, -6.042), (0.092, 0.087, 0.12), "#FB6636", glow=2.8)

    for s in (-1, 1):
        add(g, "box", (1.813 * s, -0.386, -5.432), (3.895, 0.144, 1.391), plate, (0, 12 * s, 0))
        # Separate frames retain the stepped edges of the wraparound glazing.
        for x, y, z, w, h, tilt, yaw, roll in (
            (0.359, 0.61, 7.453, 0.417, 0.394, -39, 19, -1),
            (0.836, 0.552, 7.171, 0.528, 0.398, -37, 47, -10),
        ):
            angle = (tilt, s * yaw, s * roll)
            add(g, "box", (s * x, y, z), (w + 0.021, h + 0.021, 0.047), "#535A60", angle)
            add(g, "box", (s * x, y, z), (w, h, 0.062), glass, angle)
        add(g, "box", (s * 0.33, 1.045, 6.724), (0.145, 0.137, 0.353), "#20282B", (-17, 0, -19 * s))
        add(g, "box", (s * 0.88, 1.03, 6.231), (0.019, 0.355, 0.048), "#242C30", (-12, 0, -34 * s))
        # Intake lips over dark ducts. The diagonal cheek plates follow
        # the radome, meeting it beneath the windshield and above the keel.
        add(g, "sphere", (s * 1.072, -0.012, 7.078), (0.543, 0.284, 0.268), "#5A6062")
        add(g, "cylinder", (s * 1.099, -0.029, 7.184), (0.407, 0.094, 0.187), rubber, (87, 4 * s, 15 * s))
        add(g, "box", (s * 2.701, -0.402, 3.495), (3.334, 0.092, 0.511), "#32393E", (0, -7 * s, 1 * s))
        add(g, "sphere", (s * 1.202, -1.292, 2.725), (1.211, 1.662, 7.887), "#343A3E")
        add(g, "box", (s * 1.144, -1.51, 5.626), (0.543, 0.372, 1.108), "#191E22", (9, 7 * s, 17 * s))
        add(g, "box", (s * 0.318, -0.22, 7.803), (0.305, 0.305, 0.037), rubber, (15.19, 14.68 * s, 46.97 * s))

    g = "wingbox"
    for s in (-1, 1):
        add(g, "box", (3.22 * s, 0.195, 1.76), (6.55, 0.68, 3.6), shell, (0, 4 * s, -5.22 * s))
        add(g, "box", (9.24 * s, -0.2, 1.331), (6.10, 0.36, 2.13), plate, (0, 11 * s, -5.18 * s))
        add(g, "box", (12.226 * s, 0.041, 1.08), (0.141, 1.291, 1.08), shell, (-9, 0, -10 * s))
        add(
            g,
            "sphere",
            (12.34 * s, 0.75, 1.33),
            (0.118, 0.115, 0.124),
            "#FF5132" if s < 0 else "#43ED9F",
            glow=3,
        )

    for name, x, y, z, _ in ENGINES:
        add(g, "cylinder", (x, y, z - 1.87), (0.826, 3.89, 0.836), "#393F44", (90, 0, 0))
        add(g, "sphere", (x, y - 0.342, z - 0.215), (0.568, 1.205, 0.755), "#2B3032")
        add(g, "cylinder", (x, y, z + 0.105), (0.681, 0.139, 0.684), rubber, (90, 0, 0))
        add(g, "sphere", (x, y, z + 0.351), (0.472, 0.462, 0.908), "#34383B")
        # Three balanced blade pairs, opposing rotation on adjacent engines.
        for a in (0, 60, 120):
            add(name, "box", (0, 0, 0), (0.153, 2.531, 0.074), "#1A1E20", (0, 0, a))

    # Pale wing recognition bars and a tapered tail with a position strip.
    for sign in (-1, 1):
        for x in (4.64, 5.40):
            add(
                "wingbox",
                "box",
                (x * sign, 0.419 - (x - 4.64) * 0.092, 1.76 - 0.0699 * (x - 3.22)),
                (0.374, 0.038, 3.56),
                "#CBD9DF",
                (0, 4 * sign, -5.22 * sign),
            )
    add("airlift", "sphere", (0, -0.277, -5.98), (1.37, 1.36, 2.91), "#414A50", (-6, 0, 0))
    add("airlift", "box", (0, -0.224, -7.391), (0.454, 0.037, 0.093), "#75828F", (-12, 0, 0))

    # A high-altitude, three-layer glacial fjord for the rear formation shot.
    # Keep this terrain in front of the existing skybox, clear of the aircraft.
    p = "coast"
    add(p, "box", (0, -23, -97), (330, 1, 214), "#5383A7", glow=0.96)
    for j, (x, summit, z, width, angle) in enumerate(
        [
            (-117, 14, -124, 58, 32),
            (-77, 26, -127, 55, 43),
            (-39, 18, -122, 48, 38),
            (2, 21, -132, 61, 46),
            (49, 27, -128, 68, 36),
            (98, 19, -125, 72, 42),
            (-63, 6, -91, 50, 28),
            (59, 8, -99, 64, 38),
            (89, 12, -84, 46, 29),
        ]
    ):
        a = np.radians(angle)
        high = 0.5 * width * (np.cos(a) + np.sin(a))
        add(
            p,
            "box",
            (x, summit - high, z),
            (width, width, 10),
            "#8BA8BD" if j < 6 else "#638099",
            (0, 0, angle),
            1.02,
        )
    for sign in (-1, 1):
        add(p, "sphere", (sign * 57, -24, -63), (71, 10, 48), "#536A75", glow=0.81)
        add(p, "sphere", (sign * 74, -23, -41), (63, 13, 57), "#415666", glow=0.85)


def build_cabin():
    """Rich tactical MTF Epsilon-11 cargo cabin.
    Floor Y=0, ceiling Y=2.65, width X in [-1.8, +1.8], nose Z=-5.6, tail ramp hinge Z=+4.55.
    """
    c = "cabin"
    add(c, "box", (0, -0.12, -0.5), (3.65, 0.24, 10.4), "#181E26")
    add(c, "box", (0, 0.01, -0.4), (1.36, 0.03, 9.8), "#222A33")
    for tz in (-4.4, -2.8, -1.2, 0.4, 2.0, 3.6):
        add(c, "box", (0, 0.025, tz), (1.24, 0.02, 0.16), "#323D4A")
    for side in (-1, 1):
        add(c, "box", (side * 0.78, 0.02, -0.4), (0.08, 0.025, 9.6), "#404B59")
    add(c, "box", (0, 0.025, 4.38), (2.95, 0.03, 0.22), "#E99831", glow=0.4)

    for side in (-1, 1):
        add(c, "box", (side * 1.82, 1.15, -0.5), (0.18, 2.35, 10.4), "#171D24")
        add(c, "box", (side * 1.48, 2.38, -0.5), (0.18, 0.98, 10.4), "#141A21", euler=(0, 0, side * 38))
        add(c, "cylinder", (side * 1.62, 1.92, -0.6), (0.065, 9.4, 0.065), "#424D5C", euler=(90, 0, 0))
        add(c, "box", (side * 1.69, 1.32, -0.6), (0.08, 0.12, 9.4), "#262F3A")
        add(c, "box", (side * 1.71, 1.05, -0.8), (0.03, 0.16, 8.6), "#22538A", glow=0.35)
    add(c, "box", (0, 2.72, -0.5), (2.45, 0.18, 10.4), "#12171E")
    add(c, "box", (0, 1.35, -5.65), (3.7, 2.8, 0.22), "#11161C")
    add(c, "box", (0, 1.12, -5.50), (0.98, 1.95, 0.10), "#1D2530")
    add(c, "box", (0, 1.56, -5.43), (0.56, 0.34, 0.06), "#2D5F7D", glow=0.8)

    for rz in (-3.8, -1.6, 0.3, 2.7, 4.35):
        for side in (-1, 1):
            add(c, "box", (side * 1.66, 1.10, rz), (0.20, 2.22, 0.19), "#252E3A")
            add(c, "box", (side * 1.34, 2.28, rz), (0.18, 0.92, 0.19), "#232C38", euler=(0, 0, side * 38))
        add(c, "box", (0, 2.58, rz), (2.25, 0.16, 0.19), "#202833")

    for side in (-1, 1):
        for sz in (-3.35, -1.68, -0.04):
            add(c, "box", (side * 1.48, 0.48, sz), (0.42, 0.08, 1.12), "#47181B")
            add(c, "box", (side * 1.62, 0.82, sz), (0.08, 0.62, 1.08), "#591B1F")
            add(c, "box", (side * 1.36, 0.24, sz), (0.084, 0.48, 0.79), "#242D39")

    # Red webbing and cargo rack on the starboard side.
    add(c, "box", (1.50, 1.18, 2.35), (0.48, 1.85, 1.95), "#1A1F26")
    add(c, "box", (1.28, 1.18, 1.42), (0.08, 1.92, 0.08), "#B82424")
    add(c, "box", (1.28, 1.18, 3.28), (0.08, 1.92, 0.08), "#B82424")
    for ry in (0.56, 1.12, 1.68, 2.08):
        add(c, "box", (1.44, ry, 2.35), (0.46, 0.075, 1.96), "#C72828")
    add(c, "box", (1.48, 0.84, 1.95), (0.40, 0.40, 0.78), "#353D38")
    add(c, "box", (1.48, 0.84, 2.85), (0.40, 0.40, 0.72), "#424B54")
    add(c, "box", (1.48, 1.40, 2.38), (0.38, 0.44, 1.18), "#85909C")
    add(c, "box", (1.29, 1.40, 2.38), (0.04, 0.08, 1.02), "#242C36")

    # Signal panel and extinguisher on the opposite bulkhead.
    add(c, "box", (-1.62, 1.52, 1.55), (0.18, 1.25, 0.92), "#11161C")
    add(c, "box", (-1.53, 2.00, 1.55), (0.08, 0.14, 0.72), "#2B3542")
    add(c, "box", (-1.53, 1.04, 1.55), (0.08, 0.14, 0.72), "#2B3542")
    add(c, "box", (-1.54, 1.58, 2.75), (0.20, 0.85, 0.56), "#1E2732")
    add(c, "cylinder", (-1.46, 1.18, 2.80), (0.15, 0.50, 0.15), "#A62222")

    # Tail Ramp Portal Arch
    add(c, "box", (0, 2.52, 4.52), (3.55, 0.34, 0.34), "#11161C")
    for side in (-1, 1):
        add(c, "box", (side * 1.68, 1.25, 4.52), (0.32, 2.65, 0.34), "#11161C")

    # Rear fairing. The top leaf clears the lower ramp as it unfolds.
    add("hood", "box", (0, 0.10, 1.73), (3.28, 0.30, 3.51), "#10171F")
    add("hood", "box", (0, -0.057, 3.32), (2.75, 0.123, 0.254), "#212A32")
    add("hood", "box", (0, -0.057, 1.42), (3.16, 0.103, 0.187), "#202B35")
    for side in (-1, 1):
        add("hood", "box", (1.685 * side, -1.05, 1.67), (0.18, 2.44, 3.45), "#19242B", (0, 0, 2 * side))

    # --- Articulated Hydraulic Tail Ramp (pivot at Z=4.55, Y=0.0) ---
    add("ramp", "box", (0, -0.09, 1.55), (3.15, 0.18, 3.15), "#202832")
    for rz in (0.35, 0.95, 1.55, 2.15, 2.75):
        add("ramp", "box", (0, 0.015, rz), (2.72, 0.03, 0.11), "#364250")
    for side in (-1, 1):
        add("ramp", "box", (side * 1.48, 0.14, 1.55), (0.16, 0.32, 3.15), "#161D26")
        add("ramp", "box", (side * 1.32, 0.02, 1.55), (0.09, 0.03, 2.95), "#C0D8EE", glow=0.6)
        add("strut" + str(side), "cylinder", (0, 0, 0), (0.052, 1, 0.052), "#657886")

    # --- Switchable RED Emergency Cabin Lights (Acts 2 - 5A) ---
    add("lamp_red", "box", (-1.505, 1.54, 1.55), (0.08, 0.34, 0.26), "#FF4626", glow=4.4)
    for lz in (-3.25, -0.63, 1.95):
        add("lamp_red", "box", (0, 2.54, lz), (0.48, 0.045, 0.074), "#FF2820", glow=4.2)
    for side in (-1, 1):
        for lz in (-1.85, 2.38):
            add("lamp_red", "box", (side * 1.68, 2.02, lz), (0.06, 0.10, 0.55), "#FF261E", glow=3.8)

    # --- Switchable GREEN 'GO' Cabin Lights (Acts 5B - 7, snaps on at 13.55s!) ---
    add("lamp_green", "box", (-1.505, 1.54, 1.55), (0.08, 0.34, 0.26), "#2ACA83", glow=4.5)
    for lz in (-3.25, -0.63, 1.95):
        add("lamp_green", "box", (0, 2.54, lz), (0.48, 0.045, 0.074), "#2EA980", glow=3.4)
    for side in (-1, 1):
        for lz in (-1.85, 2.38):
            add("lamp_green", "box", (side * 1.68, 2.02, lz), (0.06, 0.10, 0.55), "#28B675", glow=3.2)

    # Alternating safety paint on the threshold, latch, and recessed landing strips.
    for ix in range(-5, 6):
        add(c, "box", (ix * 0.264, 0.045, 4.38), (0.116, 0.012, 0.235), "#171D27", (0, 24, 0))
    for side in (-1, 1):
        for z in (-2.9, -0.8, 1.3, 3.4):
            add(c, "box", (0.78 * side, 0.04, z), (0.043, 0.014, 0.243), "#FF9943", glow=2.45)
    # Cold rim + broken skyline behind the scouts. Never wash out the whole frame.
    add("ramp_glow", "box", (0, 0, 36), (96, 68, 0.6), "#CDEAFF", glow=2.97)
    for x, y, z, a in [(-16, -9, 33, 21), (-3, -11, 32, -26), (13, -9, 34, 35)]:
        add("ramp_glow", "box", (x, y, z), (24, 14, 1), "#526D88", (0, 0, a), glow=0.81)
