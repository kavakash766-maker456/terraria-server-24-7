using System;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using Terraria;
using Terraria.ID;
using Terraria.IO;
using Terraria.Utilities;
using TMain = Terraria.Main;

class HeadlessMain : Terraria.Main
{
    public void InitHeadless()
    {
        this.Initialize();
    }
}

class CleanCavernFarmsBuilder
{
    static Assembly _terraAsm = null;

    static ushort GetTileId(string name, ushort fallback)
    {
        FieldInfo f = typeof(TileID).GetField(name, BindingFlags.Public | BindingFlags.Static);
        if (f != null)
        {
            object v = f.GetValue(null);
            if (v is ushort) return (ushort)v;
            if (v is int) return (ushort)(int)v;
        }
        return fallback;
    }

    static void ClearRect(int x1, int y1, int x2, int y2)
    {
        for (int x = x1; x <= x2; x++)
        {
            for (int y = y1; y <= y2; y++)
            {
                if (!WorldGen.InWorld(x, y, 2)) continue;
                TMain.tile[x, y].ClearEverything();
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
                TMain.tile[x, y].wall = wallType;
            }
        }
    }

    static void PlaceSolidRect(int x1, int y1, int x2, int y2, ushort tileType)
    {
        for (int x = x1; x <= x2; x++)
        {
            for (int y = y1; y <= y2; y++)
            {
                if (!WorldGen.InWorld(x, y, 2)) continue;
                TMain.tile[x, y].active(true);
                TMain.tile[x, y].type = tileType;
                TMain.tile[x, y].slope(0);
                TMain.tile[x, y].halfBrick(false);
                TMain.tile[x, y].liquid = 0;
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

    static void SetWire(int x, int y, int color)
    {
        if (!WorldGen.InWorld(x, y, 2)) return;
        if (color == 1) TMain.tile[x, y].wire(true);
        else if (color == 2) TMain.tile[x, y].wire2(true);
        else if (color == 3) TMain.tile[x, y].wire3(true);
        else if (color == 4) TMain.tile[x, y].wire4(true);
    }

    static void WireViaLane(int x1, int y1, int x2, int y2, int yLane, int color)
    {
        int sy1 = y1 < yLane ? 1 : -1;
        for (int y = y1; y != yLane + sy1; y += sy1) SetWire(x1, y, color);

        int sx = x1 < x2 ? 1 : -1;
        for (int x = x1; x != x2 + sx; x += sx) SetWire(x, yLane, color);

        int sy2 = yLane < y2 ? 1 : -1;
        for (int y = yLane; y != y2 + sy2; y += sy2) SetWire(x2, y, color);
    }

    static void PlaceTeleporterWithSwitch(string label, int padCenterX, int floorY, int switchOffsetX, ushort wallType, int wireColor)
    {
        PlaceSolidRect(padCenterX - 2, floorY, padCenterX + 2, floorY, TileID.GrayBrick);
        ClearRect(padCenterX - 2, floorY - 3, padCenterX + 2, floorY - 1);
        FillWall(padCenterX - 2, floorY - 3, padCenterX + 2, floorY - 1, wallType);
        WorldGen.PlaceTile(padCenterX, floorY - 1, TileID.Teleporter, mute: true, forced: true);

        int swX = padCenterX + switchOffsetX;
        int swY = floorY - 2;
        WorldGen.PlaceTile(swX, swY, TileID.Switches, mute: true, forced: true);
        SetWire(swX, swY, wireColor);
        SetWire(swX, floorY - 1, wireColor);
        int sx = swX < padCenterX ? 1 : -1;
        for (int x = swX; x != padCenterX + sx; x += sx) SetWire(x, floorY - 1, wireColor);

        for (int x = padCenterX - 2; x <= padCenterX + 2; x++)
        {
            for (int y = floorY - 3; y <= floorY; y++)
            {
                if (WorldGen.InWorld(x, y, 2))
                {
                    WorldGen.SquareTileFrame(x, y, true);
                    WorldGen.SquareWallFrame(x, y, true);
                }
            }
        }
        bool tpOk = TMain.tile[padCenterX, floorY - 1].active() && TMain.tile[padCenterX, floorY - 1].type == TileID.Teleporter;
        bool swOk = TMain.tile[swX, swY].active() && TMain.tile[swX, swY].type == TileID.Switches;
        Console.WriteLine("TP [" + label + "] (" + padCenterX + "," + (floorY - 1) + ") tpOk=" + tpOk + " swOk=" + swOk + " color=" + wireColor);
    }

    static void BuildCleanVolcanoFarm(
        string name,
        int fx,
        int fy,
        ushort biomeTileLeft,
        ushort biomeTileRight,
        ushort conveyorLeftId,
        ushort conveyorRightId,
        ushort waterCandleId,
        ushort shadowCandleId,
        ushort gnomeId)
    {
        Console.WriteLine("Building clean 1.4.6 Volcano Farm [" + name + "] at (" + fx + "," + fy + ")...");
        int halfWidth = 84;
        int left = fx - halfWidth;
        int right = fx + halfWidth;

        // 1. 168x68 enclosed Cavern spawn box (player-placed GrayBrick wall below fy+3 blocks under-spawns)
        ClearRect(left, fy - 42, right, fy + 24);
        PlaceSolidRect(left - 2, fy - 44, right + 2, fy - 43, TileID.GrayBrick);
        PlaceSolidRect(left - 2, fy - 44, left - 1, fy + 26, TileID.GrayBrick);
        PlaceSolidRect(right + 1, fy - 44, right + 2, fy + 26, TileID.GrayBrick);
        PlaceSolidRect(left - 2, fy + 25, right + 2, fy + 26, TileID.GrayBrick);
        FillWall(left, fy + 3, right, fy + 24, WallID.GrayBrick);

        // 2. Conveyor Belt Spawn Runways (fy + 2) with Biome Stone directly below (fy + 3) + Biome cluster
        PlaceSolidRect(left, fy + 2, fx - 10, fy + 2, conveyorRightId);
        PlaceSolidRect(left, fy + 3, fx - 10, fy + 3, biomeTileLeft);
        PlaceSolidRect(fx + 10, fy + 2, right, fy + 2, conveyorLeftId);
        PlaceSolidRect(fx + 10, fy + 3, right, fy + 3, biomeTileRight);
        PlaceSolidRect(fx - 15, fy + 12, fx + 15, fy + 18, biomeTileLeft);

        // 3. Hammered Volcano Funnel (fx - 9 .. fx + 9) + Shallow 1-tile-thick Lava Kill Pit
        for (int step = 0; step < 6; step++)
        {
            int lx = fx - 9 + step;
            int rx = fx + 9 - step;
            int ry = fy + 2 - step;
            PlaceSolidRect(lx, ry, lx, fy + 2, TileID.GrayBrick);
            PlaceSolidRect(rx, ry, rx, fy + 2, TileID.GrayBrick);
            TMain.tile[lx, ry].slope(2);
            TMain.tile[rx, ry].slope(1);
        }
        PlaceSolidRect(fx - 3, fy - 2, fx + 3, fy - 2, TileID.GrayBrick);
        for (int x = fx - 3; x <= fx + 3; x++)
        {
            TMain.tile[x, fy - 3].active(false);
            TMain.tile[x, fy - 3].liquid = 45;
            TMain.tile[x, fy - 3].liquidType(1);
        }

        // 4. Vanilla Auto-Collect AFK Box directly below Lava Pit (head at fy-1, feet at fy+1 -> 2 tiles from loot!)
        ClearRect(fx - 5, fy - 1, fx + 5, fy + 1);
        FillWall(fx - 5, fy - 1, fx + 5, fy + 1, WallID.GrayBrick);
        PlaceSolidRect(fx - 6, fy + 2, fx + 6, fy + 3, TileID.GrayBrick);
        ClearRect(fx - 6, fy - 1, fx - 6, fy + 1);
        ClearRect(fx + 6, fy - 1, fx + 6, fy + 1);
        WorldGen.PlaceDoor(fx - 6, fy, TileID.ClosedDoor);
        WorldGen.PlaceDoor(fx + 6, fy, TileID.ClosedDoor);

        WorldGen.PlaceTile(fx, fy + 1, TileID.Campfire, mute: true, forced: true);
        WorldGen.PlaceTile(fx - 2, fy + 1, waterCandleId, mute: true, forced: true);
        WorldGen.PlaceTile(fx + 2, fy + 1, shadowCandleId, mute: true, forced: true);
        WorldGen.PlaceTile(fx + 3, fy + 1, gnomeId, mute: true, forced: true);
        WorldGen.PlaceChest(fx - 5, fy + 1, TileID.Containers);
        WorldGen.PlaceChest(fx + 4, fy + 1, TileID.Containers);

        // 5. Safe Teleporter Entry Room OUTSIDE spawn box (fx - 96 .. fx - 87) + lit under-floor hallway to AFK Box
        int entryX = fx - 92;
        ClearRect(entryX - 4, fy + 2, entryX + 4, fy + 7);
        FillWall(entryX - 4, fy + 2, entryX + 4, fy + 7, WallID.GrayBrick);
        PlaceSolidRect(entryX - 5, fy + 1, entryX + 5, fy + 1, TileID.GrayBrick);
        PlaceSolidRect(entryX - 5, fy + 8, entryX + 5, fy + 9, TileID.GrayBrick);
        PlaceSolidRect(entryX - 5, fy + 1, entryX - 5, fy + 9, TileID.GrayBrick);
        // Hallway under spawn runway (entryX + 5 .. fx - 6) at fy + 4 .. fy + 7
        ClearRect(entryX + 5, fy + 4, fx - 6, fy + 7);
        FillWall(entryX + 5, fy + 4, fx - 6, fy + 7, WallID.GrayBrick);
        PlaceSolidRect(entryX + 5, fy + 8, fx - 6, fy + 9, TileID.GrayBrick);
        // Platform stairs up into AFK Box left door (fx - 10 .. fx - 7)
        ClearRect(fx - 10, fy - 1, fx - 7, fy + 3);
        FillWall(fx - 10, fy - 1, fx - 7, fy + 3, WallID.GrayBrick);
        PlacePlatformLine(fx - 10, fx - 7, fy + 2);
        PlacePlatformLine(fx - 10, fx - 7, fy + 5);
        for (int tx = entryX; tx <= fx - 12; tx += 14)
        {
            WorldGen.PlaceTile(tx, fy + 5, TileID.Torches, mute: true, forced: true);
        }

        // Frame farm
        for (int x = entryX - 6; x <= right + 3; x++)
        {
            for (int y = fy - 45; y <= fy + 27; y++)
            {
                if (WorldGen.InWorld(x, y, 2))
                {
                    WorldGen.SquareTileFrame(x, y, true);
                    WorldGen.SquareWallFrame(x, y, true);
                }
            }
        }
    }

    static int Main(string[] args)
    {
        AppDomain.CurrentDomain.AssemblyResolve += (sender, eventArgs) =>
        {
            string shortName = new AssemblyName(eventArgs.Name).Name + ".dll";
            if (_terraAsm == null)
            {
                string exePath = File.Exists("/tmp/builder_libs/TerrariaServer.exe")
                    ? "/tmp/builder_libs/TerrariaServer.exe"
                    : Path.GetFullPath("bin/TerrariaServer.exe");
                _terraAsm = Assembly.LoadFrom(exePath);
            }
            foreach (string resName in _terraAsm.GetManifestResourceNames())
            {
                if (resName.EndsWith(shortName, StringComparison.OrdinalIgnoreCase))
                {
                    using (Stream s = _terraAsm.GetManifestResourceStream(resName))
                    {
                        if (s == null) return null;
                        byte[] buf = new byte[s.Length];
                        int read = 0;
                        while (read < buf.Length)
                        {
                            int n = s.Read(buf, read, buf.Length - read);
                            if (n <= 0) break;
                            read += n;
                        }
                        return Assembly.Load(buf);
                    }
                }
            }
            return null;
        };
        InitProgram();
        return Run(args);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static void InitProgram()
    {
        string saveDir = Path.GetFullPath("worlds");
        Type prog = typeof(Terraria.Program);
        FieldInfo f = prog.GetField("SavePath", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
        if (f != null) f.SetValue(null, saveDir);
        PropertyInfo p = prog.GetProperty("SavePath", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
        if (p != null && p.CanWrite) p.SetValue(null, saveDir, null);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static int Run(string[] args)
    {
        if (args.Length == 0) return 1;
        string worldPath = Path.GetFullPath(args[0]);
        if (!File.Exists(worldPath)) return 1;

        Console.WriteLine("Initializing headless Terraria engine for Clean Cavern Farms + 4-Color Teleporters...");
        TMain.dedServ = true;
        TMain.rand = new UnifiedRandom();
        try { Lang.InitializeLegacyLocalization(); } catch {}

        HeadlessMain m = new HeadlessMain();
        try { m.InitHeadless(); } catch {}

        TMain.ActiveWorldFileData = WorldFile.GetAllMetadata(worldPath, false);
        WorldFile.LoadWorld();
        if (WorldGen.loadFailed) return 2;

        int sx = TMain.spawnTileX;
        int sy = TMain.spawnTileY;
        int hx = sx + 55; // Existing Hellevator (Red Wire at hx+3 = sx+58)
        int cfy = (int)((TMain.rockLayer + TMain.UnderworldLayer) / 2);

        ushort conveyorLeftId = GetTileId("ConveyorBeltLeft", 421);
        ushort conveyorRightId = GetTileId("ConveyorBeltRight", 422);
        ushort waterCandleId = GetTileId("WaterCandle", 49);
        ushort shadowCandleId = GetTileId("ShadowCandle", 646);
        ushort gnomeId = GetTileId("GardenGnome", 567);
        ushort pearlstoneId = GetTileId("Pearlstone", 117);
        ushort crimstoneId = GetTileId("Crimstone", 203);
        ushort ebonstoneId = GetTileId("Ebonstone", 25);
        ushort chlorophyteId = GetTileId("Chlorophyte", 211);

        // 1. THREE CAVERN VOLCANO FARMS (Right of Hellevator, zero surface clutter!)
        int cfx1 = hx + 125;
        int cfx2 = hx + 335;
        int cfx3 = hx + 545;

        BuildCleanVolcanoFarm("CavernAllBiome", cfx1, cfy, TileID.Stone, TileID.Stone, conveyorLeftId, conveyorRightId, waterCandleId, shadowCandleId, gnomeId);
        BuildCleanVolcanoFarm("HallowRodOfDiscord", cfx2, cfy, pearlstoneId, pearlstoneId, conveyorLeftId, conveyorRightId, waterCandleId, shadowCandleId, gnomeId);
        BuildCleanVolcanoFarm("EvilSoulsIchor", cfx3, cfy, crimstoneId, ebonstoneId, conveyorLeftId, conveyorRightId, waterCandleId, shadowCandleId, gnomeId);

        // 2. MUSHROOM, TRUFFLE WORM & JUNGLE BAIT FARM (Left of Hellevator, zero overlap with hx+3!)
        int cfx4 = hx - 125;
        Console.WriteLine("Building Mushroom + Jungle Bait Farm at (" + cfx4 + "," + cfy + ")...");
        ClearRect(cfx4 - 45, cfy - 22, cfx4 + 45, cfy + 14);
        PlaceSolidRect(cfx4 - 47, cfy - 24, cfx4 + 47, cfy - 23, TileID.GrayBrick);
        PlaceSolidRect(cfx4 - 47, cfy + 13, cfx4 + 47, cfy + 14, TileID.GrayBrick);
        PlaceSolidRect(cfx4 - 47, cfy - 24, cfx4 - 46, cfy + 14, TileID.GrayBrick);
        PlaceSolidRect(cfx4 + 46, cfy - 24, cfx4 + 47, cfy + 14, TileID.GrayBrick);
        FillWall(cfx4 - 45, cfy - 22, cfx4 + 45, cfy + 12, WallID.GrayBrick);
        // Top 2 rows: MushroomGrass; Bottom 2 rows: JungleGrass
        for (int row = 0; row < 4; row++)
        {
            int ry = cfy + 6 - (row * 6);
            PlaceSolidRect(cfx4 - 38, ry, cfx4 + 38, ry, TileID.Mud);
            ushort grassType = (row < 2) ? TileID.JungleGrass : TileID.MushroomGrass;
            for (int x = cfx4 - 38; x <= cfx4 + 38; x++) TMain.tile[x, ry].type = grassType;
            WorldGen.PlaceTile(cfx4 - 36, ry - 1, TileID.Torches, mute: true, forced: true);
            WorldGen.PlaceTile(cfx4 + 36, ry - 1, TileID.Torches, mute: true, forced: true);
        }
        PlaceSolidRect(cfx4 - 10, cfy + 9, cfx4 + 10, cfy + 12, TileID.Mud);
        PlaceSolidRect(cfx4 - 2, cfy + 10, cfx4 + 2, cfy + 11, chlorophyteId);
        WorldGen.PlaceChest(cfx4 - 16, cfy + 12, TileID.Containers);
        WorldGen.PlaceChest(cfx4 + 15, cfy + 12, TileID.Containers);

        // 3. CLEAN 1-STORY HOME TELEPORTER ROOM ON STARTER MANOR ROOF (4 pads, 4 UNIQUE WIRE COLORS!)
        int galLeft = sx - 28;
        int galRight = sx - 4;
        int galFloor = sy - 9;
        int galRoof = sy - 16;

        ClearRect(galLeft + 1, galRoof + 1, galRight - 1, galFloor - 1);
        FillWall(galLeft + 1, galRoof + 1, galRight - 1, galFloor - 1, WallID.GrayBrick);
        FillWall(galLeft + 3, galRoof + 2, galRight - 3, galFloor - 2, WallID.Glass);
        PlaceSolidRect(galLeft, galRoof, galRight, galRoof, TileID.RedBrick);
        PlaceSolidRect(galLeft - 1, galRoof - 1, galRight + 1, galRoof - 1, TileID.RedBrick);
        PlaceSolidRect(galLeft, galRoof, galLeft, galFloor - 1, TileID.GrayBrick);
        PlaceSolidRect(galRight, galRoof, galRight, galFloor - 1, TileID.GrayBrick);
        ClearRect(sx - 17, galFloor, sx - 15, galFloor);
        FillWall(sx - 17, galFloor, sx - 15, galFloor, WallID.GrayBrick);
        PlacePlatformLine(sx - 17, sx - 15, galFloor);
        WorldGen.PlaceTile(galLeft + 2, galRoof + 2, TileID.Torches, mute: true, forced: true);
        WorldGen.PlaceTile(galRight - 2, galRoof + 2, TileID.Torches, mute: true, forced: true);

        // 4 UNIQUE WIRE COLORS -> ZERO POSSIBLE CROSS-TALK!
        // #1 Blue (2): Home(sx-25) <-> CavernAllBiome Entry(cfx1-92, cfy+8)
        PlaceTeleporterWithSwitch("1-CavernAllBiome", sx - 25, galFloor, 2, WallID.GrayBrick, 2);
        PlaceTeleporterWithSwitch("1-CavernAllBiome-Dest", cfx1 - 92, cfy + 8, 2, WallID.GrayBrick, 2);
        WireViaLane(sx - 25, galFloor - 1, cfx1 - 92, cfy + 7, sy + 5, 2);

        // #2 Green (3): Home(sx-20) <-> HallowRodOfDiscord Entry(cfx2-92, cfy+8)
        PlaceTeleporterWithSwitch("2-Hallow", sx - 20, galFloor, 2, WallID.GrayBrick, 3);
        PlaceTeleporterWithSwitch("2-Hallow-Dest", cfx2 - 92, cfy + 8, 2, WallID.GrayBrick, 3);
        WireViaLane(sx - 20, galFloor - 1, cfx2 - 92, cfy + 7, sy + 7, 3);

        // #3 Yellow (4): Home(sx-12) <-> EvilSouls Entry(cfx3-92, cfy+8)
        PlaceTeleporterWithSwitch("3-EvilSouls", sx - 12, galFloor, -2, WallID.GrayBrick, 4);
        PlaceTeleporterWithSwitch("3-EvilSouls-Dest", cfx3 - 92, cfy + 8, 2, WallID.GrayBrick, 4);
        WireViaLane(sx - 12, galFloor - 1, cfx3 - 92, cfy + 7, sy + 9, 4);

        // #4 Red (1, LEFT ONLY!): Home(sx-7) <-> Mushroom+Jungle(cfx4+35, cfy+13)
        PlaceTeleporterWithSwitch("4-MushroomJungle", sx - 7, galFloor, -2, WallID.GrayBrick, 1);
        PlaceTeleporterWithSwitch("4-MushroomJungle-Dest", cfx4 + 35, cfy + 13, 2, WallID.GrayBrick, 1);
        WireViaLane(sx - 7, galFloor - 1, cfx4 + 35, cfy + 12, sy + 11, 1);

        // Frame Home Gallery
        for (int x = galLeft - 2; x <= galRight + 2; x++)
        {
            for (int y = galRoof - 2; y <= galFloor + 2; y++)
            {
                if (WorldGen.InWorld(x, y, 2))
                {
                    WorldGen.SquareTileFrame(x, y, true);
                    WorldGen.SquareWallFrame(x, y, true);
                }
            }
        }

        Console.WriteLine("Saving clean restored world with 4 Pro Cavern Farms + 4-Color Teleporters...");
        WorldFile.SaveWorld(false);
        Console.WriteLine("CLEAN_CAVERN_FARMS_DONE!");
        return 0;
    }
}
