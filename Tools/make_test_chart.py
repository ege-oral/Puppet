import json, sys

notes = []
def tap(beat, *keys): notes.append({"beat": beat, "type": "tap", "keys": list(keys), "length": 0})
def hold(beat, length, *keys): notes.append({"beat": beat, "type": "hold", "keys": list(keys), "length": length})

# 1 bar count-in (beats 0-3), notes start at beat 4.

# A) Single taps, every 2 beats - learn the grid (4-19)
for i, k in enumerate(["F", "J", "F", "J", "D", "K", "S", "L"]):
    tap(4 + i * 2, k)

# B) Chords (20-35): 2-key, then 3-key
for i, ks in enumerate([("F", "J"), ("D", "K"), ("F", "J"), ("S", "L"),
                        ("A", "F", "J"), ("D", "K", "Semicolon"), ("Z", "M"), ("A", "Semicolon")]):
    tap(20 + i * 2, *ks)

# C) Holds (36-51)
hold(36, 3, "F")
hold(40, 3, "J")
hold(44, 3, "D", "K")
hold(48, 3, "X", "Comma")      # both legs up

# D) Anchor + taps (52-75): pin one limb, work with the other hand
hold(52, 7, "A")
for i, k in enumerate(["J", "K", "L", "K", "J", "K"]):
    tap(53 + i, k)
hold(60, 7, "Semicolon")
for i, k in enumerate(["F", "D", "S", "D", "F", "G"]):
    tap(61 + i, k)
hold(68, 7, "Q", "Z")           # left arm + left leg pinned
for i, k in enumerate(["P", "O", "I", "O"]):
    tap(69 + i * 1.5, k)

# E) Chaos (76-107): bursts, stretch chords, anchor while bursting
for i, k in enumerate(["J", "K", "J", "K", "L", "K", "J", "H"]):
    tap(76 + i * 0.5, k)
tap(80, "Q", "P")
tap(82, "Z", "Slash")
tap(84, "Q", "P", "Z", "Slash")   # full stretch
for i, k in enumerate(["F", "D", "F", "D", "S", "D", "F", "G"]):
    tap(88 + i * 0.5, k)
hold(92, 7, "A", "S")
for i, k in enumerate(["J", "K", "L", "J", "K", "L", "K", "J", "U", "I", "O", "P"]):
    tap(92.5 + i * 0.5, k)
tap(100, "W", "O")
tap(101, "X", "Period")
tap(102, "W", "O", "X", "Period")
hold(104, 3, "Q", "P", "Z", "Slash")  # final pose

chart = {"title": "Prototype Test (metronome)", "bpm": 100, "lengthBeats": 110, "notes": notes}
with open(sys.argv[1], "w") as f:
    json.dump(chart, f, indent=1)
print(len(notes), "notes")
