# WatchKit
Unity 6000.7.1f1 / URP 17.7.0. 1 unit = 1 m. Unity +Z forward, +Y up.
Watch_C, Watch_B, Watch_A, Watch_S are nested prefab examples. Use Prefabs for individual parts with shared URP materials. The embedded FBX materials are for interchange.
Attach matching modules under Motor_FL, Motor_FR, Motor_BL, Motor_BR, CameraMount, BatteryMount and AccessoryMount at local zero, identity, unit scale. Rotate Rotor about local Y, Camera C/B/A Pitch about local X. S is a fixed sensor. Motor spacing is 292 x 248 mm.
The catalog runs C B A S across and Frame, Engine, Battery, Camera, Accessory down. Each item is framed independently. Showcase combines A frame, C motors, B battery, C camera and A accessory.
High-detail visual meshes for close inspection. Approx. 0.31–0.57 million triangles per assembled drone. No physics, LODs, gameplay or flight scripts. UV0 uses overlapping tiled surface projections. Generate separate lightmap UVs if needed.
ArtSource/WatchKit contains Blender 5.3 source, generation and render scripts. Run export.py on the unmodified layout in WatchKit.blend for FBX export. Kit.cs is an offline Unity Editor helper used in a separate staging project. Keep existing .meta files with all assets.
