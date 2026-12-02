// Compile & run on Linux runner:
// mcs -r:bin/TerrariaServer.exe -out:/tmp/base_builder.exe scripts/build_starter_base.cs && MONO_PATH=bin mono /tmp/base_builder.exe worlds/FilmFeed_1461_Epic.wld
using System;
using System.IO;
using Terraria;
using Terraria.ID;
using Terraria.IO;
using Terraria.Utilities;

class StarterBaseBuilder
{
    static void ClearRect(int x1, int y1, int x2, int y2)
    {
        for (int x = x1; x <= x2; x++)
        {
            for (int y = y1; y <= y2; y++)
            {
                if (!WorldGen.InWorld(x, y, 2)) continue;
                Main.tile[x, y].ClearEverything();
            }
        }
    }

    static void FillWall(int x1, int y1, int x2, int y2, ushort wallType)
    {
        for (int x = x1; x <= x2; x++)
        {
            for (int y = y1; y <= y2; y++)
            {
                if (!WorldGen.InWorld(x, y, 2)) continue;
                Main.tile[x, y].wall = wallType;
            }
        }
    }

    static void PlaceSolidLine(int x1, int y1, int x2, int y2, ushort tileType)
    {
        for (int x = x1; x <= x2; x++)
        {
            for (int y = y1; y <= y2; y++)
            {
                if (!WorldGen.InWorld(x, y, 2)) continue;
                Main.tile[x, y].active(true);
                Main.tile[x, y].type = tileType;
                Main.tile[x, y].slope(0);
                Main.tile[x, y].halfBrick(false);
            }
        }
    }

    static void PlacePlatformLine(int x1, int x2, int y)
    {
        for (int x = x1; x <= x2; x++)
        {
            if (!WorldGen.InWorld(x, y, 2)) continue;
            WorldGen.PlaceTile(x, y, TileID.Platforms, mute: true, forced: true);
        }
    }

    static void BuildNpcRoom(int leftX, int floorY, int width, int height, bool hasLeftDoor, bool hasRightDoor)
    {
        int rightX = leftX + width - 1;
        int roofY = floorY - height;

        // Clear interior & place cozy wood + glass window backwall
        ClearRect(leftX + 1, roofY + 1, rightX - 1, floorY - 1);
        FillWall(leftX + 1, roofY + 1, rightX - 1, floorY - 1, WallID.Wood);
        FillWall(leftX + 3, roofY + 2, rightX - 3, floorY - 2, WallID.Glass);

        // Floor & Roof
        PlaceSolidLine(leftX, floorY, rightX, floorY, TileID.WoodBlock);
        PlaceSolidLine(leftX, roofY, rightX, roofY, TileID.WoodBlock);

        // Side walls (leave 3-tile door openings if ground floor)
        PlaceSolidLine(leftX, roofY, leftX, hasLeftDoor ? floorY - 4 : floorY, TileID.WoodBlock);
        PlaceSolidLine(rightX, roofY, rightX, hasRightDoor ? floorY - 4 : floorY, TileID.WoodBlock);

        if (hasLeftDoor) WorldGen.PlaceDoor(leftX, floorY - 2, TileID.ClosedDoor);
        if (hasRightDoor) WorldGen.PlaceDoor(rightX, floorY - 2, TileID.ClosedDoor);

        // Table, Chair, and Torches (100% valid NPC housing)
        int midX = leftX + width / 2;
        WorldGen.PlaceTile(midX, floorY - 1, TileID.Tables, mute: true, forced: true);
        WorldGen.PlaceTile(midX - 2, floorY - 1, TileID.Chairs, mute: true, forced: true);
        WorldGen.PlaceTile(leftX + 2, roofY + 2, TileID.Torches, mute: true, forced: true);
        WorldGen.PlaceTile(rightX - 2, roofY + 2, TileID.Torches, mute: true, forced: true);
    }

    static int Main(string[] args)
    {
        if (args.Length == 0)
        {
            Console.WriteLine("Usage: base_builder.exe <world_path>");
            return 1;
        }
        string worldPath = Path.GetFullPath(args[0]);
        if (!File.Exists(worldPath))
        {
            Console.WriteLine("World not found: " + worldPath);
            return 1;
        }

        Console.WriteLine("Loading Terraria 1.4.6.1 world: " + worldPath);
        Main.dedServ = true;
        Main.rand = new UnifiedRandom();
        try { Lang.InitializeLegacyLocalization(); } catch { }
        try { new Main().Initialize(); } catch { }

        Main.worldPathName = worldPath;
        WorldFile.LoadWorld(false);
        if (Main.loadFailed)
        {
            Console.WriteLine("Failed to load world.");
            return 2;
        }

        int sx = Main.spawnTileX;
        int sy = Main.spawnTileY;
        Console.WriteLine("Spawn located at X=" + sx + ", Y=" + sy);

        // 1. Level Spawn Courtyard & Foundation (sx - 28 to sx + 48)
        ClearRect(sx - 28, sy - 26, sx + 48, sy - 1);
        PlaceSolidLine(sx - 28, sy, sx + 48, sy + 2, TileID.GrayBrick);
        FillWall(sx - 28, sy, sx + 48, sy + 2, WallID.GrayBrick);

        // Campfire & Spawn Torches
        WorldGen.PlaceTile(sx, sy - 1, TileID.Campfire, mute: true, forced: true);
        WorldGen.PlaceTile(sx - 4, sy - 1, TileID.Torches, mute: true, forced: true);
        WorldGen.PlaceTile(sx + 4, sy - 1, TileID.Torches, mute: true, forced: true);

        // 2. Starter Crafting & Storage Manor (Left of Spawn: sx - 26 to sx - 6)
        int hallLeft = sx - 26;
        int hallRight = sx - 6;
        int hallHeight = 8;
        int hallRoof = sy - hallHeight;
        ClearRect(hallLeft + 1, hallRoof + 1, hallRight - 1, sy - 1);
        FillWall(hallLeft + 1, hallRoof + 1, hallRight - 1, sy - 1, WallID.GrayBrick);
        FillWall(hallLeft + 3, hallRoof + 2, hallRight - 3, sy - 3, WallID.Glass);
        PlaceSolidLine(hallLeft, hallRoof, hallRight, hallRoof, TileID.RedBrick);
        PlaceSolidLine(hallLeft - 1, hallRoof - 1, hallRight + 1, hallRoof - 1, TileID.RedBrick);
        PlaceSolidLine(hallLeft, hallRoof, hallLeft, sy - 4, TileID.GrayBrick);
        PlaceSolidLine(hallRight, hallRoof, hallRight, sy - 4, TileID.GrayBrick);
        WorldGen.PlaceDoor(hallLeft, sy - 2, TileID.ClosedDoor);
        WorldGen.PlaceDoor(hallRight, sy - 2, TileID.ClosedDoor);

        // Crafting Stations + Bed + 4 Storage Chests
        WorldGen.PlaceTile(hallLeft + 3, sy - 1, TileID.WorkBenches, mute: true, forced: true);
        WorldGen.PlaceTile(hallLeft + 6, sy - 1, TileID.Furnaces, mute: true, forced: true);
        WorldGen.PlaceTile(hallLeft + 9, sy - 1, TileID.Anvils, mute: true, forced: true);
        WorldGen.PlaceTile(hallLeft + 12, sy - 1, TileID.Beds, mute: true, forced: true);
        for (int c = 0; c < 3; c++)
        {
            WorldGen.PlaceChest(hallLeft + 15 + (c * 2), sy - 1, TileID.Containers);
        }
        WorldGen.PlaceTile(hallLeft + 2, hallRoof + 2, TileID.Torches, mute: true, forced: true);
        WorldGen.PlaceTile(hallRight - 2, hallRoof + 2, TileID.Torches, mute: true, forced: true);

        // 3. 12-Room 3-Story NPC Hotel (Right of Spawn: sx + 8 to sx + 47)
        // 4 rooms wide (each 10 tiles wide, shared side walls = 9 step) x 3 floors high (each 6 tiles tall)
        int villageStart = sx + 8;
        for (int floor = 0; floor < 3; floor++)
        {
            int floorY = sy - (floor * 6);
            for (int col = 0; col < 4; col++)
            {
                int rx = villageStart + (col * 9);
                bool leftDoor = (floor == 0 && col == 0);
                bool rightDoor = (floor == 0 && col == 3);
                BuildNpcRoom(rx, floorY, 10, 6, leftDoor, rightDoor);

                // Add platform access in middle of each upper floor so players & NPCs can climb up
                if (floor > 0)
                {
                    PlacePlatformLine(rx + 2, rx + 4, floorY);
                }
            }
        }

        // Smooth tile framing across built area
        for (int x = sx - 30; x <= sx + 50; x++)
        {
            for (int y = sy - 28; y <= sy + 4; y++)
            {
                if (WorldGen.InWorld(x, y, 2))
                {
                    WorldGen.SquareTileFrame(x, y, true);
                    WorldGen.SquareWallFrame(x, y, true);
                }
            }
        }

        Console.WriteLine("Saving updated world with Starter Manor + 12 NPC Houses...");
        WorldFile.SaveWorld(false);
        Console.WriteLine("DONE!");
        return 0;
    }
}
