# Nordrace

Unity 6 prototype for a single-player Nordschleife time trial. On play, the game loads the supplied track dataset, procedurally builds the road, and presents a name-only racer profile before driving.

## Controls
- **Q** accelerate
- **A** brake
- **N / M** steer left / right

The timer begins approximately 300 metres before the finish line. The sole car is a fictional rally-inspired NR-01, and trackside sponsor boards use fictional NORDRACE branding. No real-world sponsor marks are used.

The runtime prototype uses `Assets/Nordschleife/Data/nordschleife_track.json` through its `Resources` copy. The dataset attributes its mapped centerline to OpenStreetMap contributors (ODbL 1.0), with approximate elevation data.
