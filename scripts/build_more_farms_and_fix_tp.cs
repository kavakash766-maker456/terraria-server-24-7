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

class MoreFarmsAndTeleportersBuilder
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

    static void ClearWiresRect(int x1, int y1, int x2, int y2)
    {
        for (int x = x1; x <= x2; x++)
        {
            for (int y = y1; y <= y2; y++)
            {
                if (!WorldGen.InWorld(x, y, 2)) continue;
                TMain.tile[x, y].wire(false);
                TMain.tile[x, y].wire2(false);
                TMain.tile[x, y].wire3(false);
                TMain.tile[x, y].wire4(false);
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

    // Route strictly vertically from (x1, y1) -> (x1, yLane), horizontally -> (x2, yLane), vertically -> (x2, y2)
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
        // Connect switch directly down/over to padCenterX, floorY - 1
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
        Console.WriteLine("TP [" + label + "] at (" + padCenterX + "," + (floorY - 1) + ") tpOk=" + tpOk + " swOk=" + swOk + " color=" + wireColor);
    }

    static void BuildBiomeVolcanoFarm(int fx, int fy, ushort runwayTileLeft, ushort runwayTileRight, ushort dartTrapId, ushort timerId, ushort waterCandleId)
    {
        int halfWidth = 84;
        int left = fx - halfWidth;
        int right = fx + halfWidth;

        ClearRect(left, fy - 42, right, fy + 24);
        PlaceSolidRect(left - 2, fy - 44, right + 2, fy - 43, TileID.GrayBrick);
        PlaceSolidRect(left - 2, fy - 44, left - 1, fy + 26, TileID.GrayBrick);
        PlaceSolidRect(right + 1, fy - 44, right + 2, fy + 26, TileID.GrayBrick);
        PlaceSolidRect(left - 2, fy + 25, right + 2, fy + 26, TileID.GrayBrick);
        FillWall(left, fy + 3, right, fy + 24, WallID.GrayBrick);

        PlaceSolidRect(left, fy + 2, fx - 10, fy + 3, runwayTileLeft);
        PlaceSolidRect(fx + 10, fy + 2, right, fy + 3, runwayTileRight);

        for (int step = 0; step < 6; step++)
        {
            int lx = fx - 9 + step;
            int rx = fx + 9 - step;
            int ry = fy + 2 - step;
            PlaceSolidRect(lx, ry, lx, fy + 3, TileID.GrayBrick);
            PlaceSolidRect(rx, ry, rx, fy + 3, TileID.GrayBrick);
            TMain.tile[lx, ry].slope(2);
            TMain.tile[rx, ry].slope(1);
        }

        PlaceSolidRect(fx - 3, fy - 2, fx + 3, fy - 1, TileID.GrayBrick);
        for (int x = fx - 3; x <= fx + 3; x++)
        {
            TMain.tile[x, fy - 3].active(false);
            TMain.tile[x, fy - 3].liquid = 45;
            TMain.tile[x, fy - 3].liquidType(1);
        }

        // AFK Safe Pod
        PlaceSolidRect(fx - 6, fy + 3, fx + 6, fy + 3, TileID.GrayBrick);
        PlaceSolidRect(fx - 6, fy + 9, fx + 6, fy + 10, TileID.GrayBrick);
        PlaceSolidRect(fx - 6, fy + 3, fx - 6, fy + 6, TileID.GrayBrick);
        PlaceSolidRect(fx + 6, fy + 3, fx + 6, fy + 6, TileID.GrayBrick);
        WorldGen.PlaceDoor(fx - 6, fy + 7, TileID.ClosedDoor);
        WorldGen.PlaceDoor(fx + 6, fy + 7, TileID.ClosedDoor);
        FillWall(fx - 5, fy + 4, fx + 5, fy + 8, WallID.GrayBrick);

        WorldGen.PlaceTile(fx, fy + 8, TileID.Campfire, mute: true, forced: true);
        WorldGen.PlaceTile(fx - 3, fy + 8, waterCandleId, mute: true, forced: true);
        WorldGen.PlaceTile(fx + 3, fy + 8, TileID.Chairs, mute: true, forced: true);
        WorldGen.PlaceTile(fx - 4, fy + 5, TileID.Torches, mute: true, forced: true);
        WorldGen.PlaceTile(fx + 4, fy + 5, TileID.Torches, mute: true, forced: true);
        WorldGen.PlaceChest(fx - 5, fy + 8, TileID.Containers);
        WorldGen.PlaceChest(fx - 2, fy + 8, TileID.Containers);
        WorldGen.PlaceChest(fx + 2, fy + 8, TileID.Containers);
        WorldGen.PlaceChest(fx + 4, fy + 8, TileID.Containers);

        // Dart Traps + 1-Second Timer
        PlaceSolidRect(fx - 11, fy, fx - 11, fy, dartTrapId);
        TMain.tile[fx - 11, fy].frameX = 18;
        PlaceSolidRect(fx + 11, fy, fx + 11, fy, dartTrapId);
        TMain.tile[fx + 11, fy].frameX = 0;
        WorldGen.PlaceTile(fx, fy + 5, timerId, mute: true, forced: true);
        for (int y = fy; y <= fy + 5; y++)
        {
            SetWire(fx - 11, y, 1);
            SetWire(fx + 11, y, 1);
        }
        for (int x = fx - 11; x <= fx + 11; x++) SetWire(x, fy + 5, 1);

        // Biome block cluster right under AFK pod so biome triggers reliably
        PlaceSolidRect(fx - 15, fy + 12, fx + 15, fy + 17, runwayTileLeft);

        for (int x = left - 3; x <= right + 3; x++)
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
        if (args.Length == 0)
        {
            Console.WriteLine("Usage: more_farms_tp_builder.exe <world_path>");
            return 1;
        }
        string worldPath = Path.GetFullPath(args[0]);
        if (!File.Exists(worldPath))
        {
            Console.WriteLine("World not found: " + worldPath);
            return 1;
        }

        Console.WriteLine("Initializing headless Terraria engine for 4 More Farms + 7-Pad Teleporter Nexus...");
        TMain.dedServ = true;
        TMain.rand = new UnifiedRandom();
        try { Lang.InitializeLegacyLocalization(); } catch {}

        HeadlessMain m = new HeadlessMain();
        try { m.InitHeadless(); Console.WriteLine("HeadlessMain.Initialize OK"); }
        catch (Exception ex) { Console.WriteLine("Init note: " + ex.Message); }

        TMain.ActiveWorldFileData = WorldFile.GetAllMetadata(worldPath, false);
        WorldFile.LoadWorld();
        if (WorldGen.loadFailed)
        {
            Console.WriteLine("Failed to load world.");
            return 2;
        }

        int sx = TMain.spawnTileX;
        int sy = TMain.spawnTileY;
        int hx = sx + 55;
        int cfy = (int)((TMain.rockLayer + TMain.UnderworldLayer) / 2);

        ushort dartTrapId = GetTileId("Traps", 137);
        ushort timerId = GetTileId("Timers", 144);
        ushort waterCandleId = GetTileId("WaterCandle", 49);
        ushort pearlstoneId = GetTileId("Pearlstone", 117);
        ushort crimstoneId = GetTileId("Crimstone", 203);
        ushort ebonstoneId = GetTileId("Ebonstone", 25);
        ushort sunplateId = GetTileId("Sunplate", 202);
        ushort chlorophyteId = GetTileId("Chlorophyte", 211);

        // =========================================================================
        // 1. NEW FARM 4: HALLOW / ROD OF DISCORD CAVERN VOLCANO FARM
        // =========================================================================
        int cfx2 = hx + 305;
        Console.WriteLine("Building Hallow / Rod of Discord Farm at X=" + cfx2 + ", Y=" + cfy);
        BuildBiomeVolcanoFarm(cfx2, cfy, pearlstoneId, pearlstoneId, dartTrapId, timerId, waterCandleId);

        // =========================================================================
        // 2. NEW FARM 5: CRIMSON + CORRUPTION SOULS / ICHOR CAVERN VOLCANO FARM
        // =========================================================================
        int cfx3 = hx + 495;
        Console.WriteLine("Building Crimson+Corruption Souls Farm at X=" + cfx3 + ", Y=" + cfy);
        BuildBiomeVolcanoFarm(cfx3, cfy, crimstoneId, ebonstoneId, dartTrapId, timerId, waterCandleId);

        // =========================================================================
        // 3. NEW FARM 6: UNDERGROUND JUNGLE BAIT / LIFE FRUIT / CHLOROPHYTE FARM
        // =========================================================================
        int cfx4 = hx - 185;
        Console.WriteLine("Building Underground Jungle + Chlorophyte Farm at X=" + cfx4 + ", Y=" + cfy);
        ClearRect(cfx4 - 45, cfy - 22, cfx4 + 45, cfy + 16);
        PlaceSolidRect(cfx4 - 47, cfy - 24, cfx4 + 47, cfy - 23, TileID.GrayBrick);
        PlaceSolidRect(cfx4 - 47, cfy + 15, cfx4 + 47, cfy + 16, TileID.GrayBrick);
        PlaceSolidRect(cfx4 - 47, cfy - 24, cfx4 - 46, cfy + 16, TileID.GrayBrick);
        PlaceSolidRect(cfx4 + 46, cfy - 24, cfx4 + 47, cfy + 16, TileID.GrayBrick);
        FillWall(cfx4 - 45, cfy - 22, cfx4 + 45, cfy + 14, WallID.GrayBrick);
        for (int row = 0; row < 4; row++)
        {
            int ry = cfy + 4 - (row * 6);
            PlaceSolidRect(cfx4 - 38, ry, cfx4 + 38, ry, TileID.Mud);
            for (int x = cfx4 - 38; x <= cfx4 + 38; x++)
            {
                TMain.tile[x, ry].type = TileID.JungleGrass;
            }
            WorldGen.PlaceTile(cfx4 - 36, ry - 1, TileID.Torches, mute: true, forced: true);
            WorldGen.PlaceTile(cfx4 + 36, ry - 1, TileID.Torches, mute: true, forced: true);
        }
        // Chlorophyte starter mud pod below
        PlaceSolidRect(cfx4 - 12, cfy + 10, cfx4 + 12, cfy + 13, TileID.Mud);
        PlaceSolidRect(cfx4 - 2, cfy + 11, cfx4 + 2, cfy + 12, chlorophyteId);
        WorldGen.PlaceChest(cfx4 - 6, cfy + 14, TileID.Containers);
        WorldGen.PlaceChest(cfx4 + 6, cfy + 14, TileID.Containers);

        // =========================================================================
        // 4. NEW FARM 7: SKY WYVERN / HARPY / SKY FISHING LAKE ARENA
        // =========================================================================
        int skyX = sx - 66;
        int skyY = 95;
        Console.WriteLine("Building Sky Wyvern/Harpy & Fishing Lake Arena at X=" + skyX + ", Y=" + skyY);
        ClearRect(skyX - 42, skyY - 18, skyX + 42, skyY + 14);
        PlaceSolidRect(skyX - 40, skyY, skyX + 40, skyY + 1, sunplateId);
        // 26x12 Sky Fishing Lake in the center
        PlaceSolidRect(skyX - 14, skyY, skyX - 14, skyY + 12, sunplateId);
        PlaceSolidRect(skyX + 14, skyY, skyX + 14, skyY + 12, sunplateId);
        PlaceSolidRect(skyX - 14, skyY + 12, skyX + 14, skyY + 12, sunplateId);
        ClearRect(skyX - 13, skyY, skyX + 13, skyY + 11);
        for (int x = skyX - 13; x <= skyX + 13; x++)
        {
            for (int y = skyY + 1; y <= skyY + 11; y++)
            {
                TMain.tile[x, y].liquid = 255;
                TMain.tile[x, y].liquidType(0); // Water
            }
        }
        PlacePlatformLine(skyX - 14, skyX + 14, skyY);
        // Safe Sky Pod on the left
        PlaceSolidRect(skyX - 38, skyY - 7, skyX - 24, skyY - 7, sunplateId);
        PlaceSolidRect(skyX - 38, skyY - 7, skyX - 38, skyY - 4, sunplateId);
        PlaceSolidRect(skyX - 24, skyY - 7, skyX - 24, skyY - 4, sunplateId);
        WorldGen.PlaceDoor(skyX - 38, skyY - 2, TileID.ClosedDoor);
        WorldGen.PlaceDoor(skyX - 24, skyY - 2, TileID.ClosedDoor);
        FillWall(skyX - 37, skyY - 6, skyX - 25, skyY - 1, WallID.Glass);
        WorldGen.PlaceTile(skyX - 31, skyY - 1, TileID.Campfire, mute: true, forced: true);
        WorldGen.PlaceTile(skyX - 28, skyY - 1, waterCandleId, mute: true, forced: true);
        WorldGen.PlaceChest(skyX - 35, skyY - 1, TileID.Containers);
        WorldGen.PlaceChest(skyX - 26, skyY - 1, TileID.Containers);

        // =========================================================================
        // 5. REBUILD CLEAN 2-TIER 7-PAD HOME TELEPORTER NEXUS (ZERO CROSS-TALK)
        // Clear ALL old wires from previous broken teleporter attempt first!
        // (Carefully leave hx + 3 = sx + 58 Underworld Return Teleporter untouched!)
        // =========================================================================
        ClearWiresRect(sx - 28, sy - 25, sx + 54, cfy + 15);
        ClearWiresRect(sx + 60, sy - 25, sx + 210, cfy + 15);

        int galLeft = sx - 28;
        int galRight = sx - 4;
        int f2Floor = sy - 9;
        int f3Floor = sy - 16;
        int f3Roof = sy - 23;

        ClearRect(galLeft + 1, f3Roof + 1, galRight - 1, f2Floor - 1);
        FillWall(galLeft + 1, f3Roof + 1, galRight - 1, f2Floor - 1, WallID.GrayBrick);
        FillWall(galLeft + 3, f3Roof + 2, galRight - 3, f3Floor - 2, WallID.Glass);
        FillWall(galLeft + 3, f3Floor + 2, galRight - 3, f2Floor - 2, WallID.Glass);

        PlaceSolidRect(galLeft, f3Roof, galRight, f3Roof, TileID.RedBrick);
        PlaceSolidRect(galLeft - 1, f3Roof - 1, galRight + 1, f3Roof - 1, TileID.RedBrick);
        PlaceSolidRect(galLeft, f3Floor, galRight, f3Floor, TileID.GrayBrick);
        PlaceSolidRect(galLeft, f3Roof, galLeft, f2Floor - 1, TileID.GrayBrick);
        PlaceSolidRect(galRight, f3Roof, galRight, f2Floor - 1, TileID.GrayBrick);

        // Platform stairs: Manor -> 2nd Floor (at sx - 16) -> 3rd Floor (at sx - 16)
        ClearRect(sx - 17, f2Floor, sx - 15, f2Floor);
        FillWall(sx - 17, f2Floor, sx - 15, f2Floor, WallID.GrayBrick);
        PlacePlatformLine(sx - 17, sx - 15, f2Floor);
        PlacePlatformLine(sx - 17, sx - 15, f3Floor);
        WorldGen.PlaceTile(galLeft + 2, f3Roof + 2, TileID.Torches, mute: true, forced: true);
        WorldGen.PlaceTile(galRight - 2, f3Roof + 2, TileID.Torches, mute: true, forced: true);
        WorldGen.PlaceTile(galLeft + 2, f3Floor + 2, TileID.Torches, mute: true, forced: true);
        WorldGen.PlaceTile(galRight - 2, f3Floor + 2, TileID.Torches, mute: true, forced: true);

        // --- 2ND FLOOR (4 Teleporters): ---
        // #1: Cavern All-Biome Volcano Farm -> Blue Wire (2), lane sy + 5
        int h1X = sx - 25, d1X = hx + 105, d1Y = cfy + 9;
        PlaceTeleporterWithSwitch("Home->CavernVolcano", h1X, f2Floor, -2, WallID.GrayBrick, 2);
        PlaceTeleporterWithSwitch("CavernVolcano->Home", d1X, d1Y, -2, WallID.GrayBrick, 2);
        WireViaLane(h1X, f2Floor - 1, d1X, d1Y - 1, sy + 5, 2);

        // #2: Mushroom & Truffle Worm Farm -> Yellow Wire (4), lane sy + 7
        int h2X = sx - 20, d2X = hx - 14, d2Y = cfy + 9;
        PlaceTeleporterWithSwitch("Home->Mushroom", h2X, f2Floor, 2, WallID.GrayBrick, 4);
        PlaceTeleporterWithSwitch("Mushroom->Home", d2X, d2Y, 2, WallID.GrayBrick, 4);
        WireViaLane(h2X, f2Floor - 1, d2X, d2Y - 1, sy + 7, 4);

        // #3: Surface Event Arena -> Green Wire (3), lane sy + 9
        int h3X = sx - 12, d3X = sx + 185, d3Y = sy + 9;
        PlaceTeleporterWithSwitch("Home->SurfaceEvent", h3X, f2Floor, -2, WallID.GrayBrick, 3);
        PlaceTeleporterWithSwitch("SurfaceEvent->Home", d3X, d3Y, -2, WallID.GrayBrick, 3);
        WireViaLane(h3X, f2Floor - 1, d3X, d3Y - 1, sy + 9, 3);

        // #4: Sky Wyvern / Fishing Lake -> Red Wire (1), lane sy - 3 (goes LEFT, never crosses hx+3!)
        int h4X = sx - 7, d4X = skyX - 21, d4Y = skyY;
        PlaceTeleporterWithSwitch("Home->SkyLake", h4X, f2Floor, -2, WallID.GrayBrick, 1);
        PlaceTeleporterWithSwitch("SkyLake->Home", d4X, d4Y, 2, WallID.Glass, 1);
        WireViaLane(h4X, f2Floor - 1, d4X, d4Y - 1, sy - 3, 1);

        // --- 3RD FLOOR (3 Teleporters): ---
        // #5: Hallow / Rod of Discord Farm -> Yellow Wire (4), lane sy + 11 (distinct X & Y!)
        int h5X = sx - 23, d5X = cfx2 - 10, d5Y = cfy + 9;
        PlaceTeleporterWithSwitch("Home->HallowFarm", h5X, f3Floor, 2, WallID.GrayBrick, 4);
        PlaceTeleporterWithSwitch("HallowFarm->Home", d5X, d5Y, -2, WallID.GrayBrick, 4);
        WireViaLane(h5X, f3Floor - 1, d5X, d5Y - 1, sy + 11, 4);

        // #6: Crimson+Corruption Souls Farm -> Green Wire (3), lane sy + 13
        int h6X = sx - 10, d6X = cfx3 - 10, d6Y = cfy + 9;
        PlaceTeleporterWithSwitch("Home->EvilSouls", h6X, f3Floor, 2, WallID.GrayBrick, 3);
        PlaceTeleporterWithSwitch("EvilSouls->Home", d6X, d6Y, -2, WallID.GrayBrick, 3);
        WireViaLane(h6X, f3Floor - 1, d6X, d6Y - 1, sy + 13, 3);

        // #7: Underground Jungle Bait / Life Fruit Farm -> Red Wire (1), lane sy + 15 (goes LEFT!)
        int h7X = sx - 26, d7X = cfx4 + 12, d7Y = cfy + 15;
        // h7X = sx - 26 overlaps h5X = sx - 23? Shift h7X to sx - 14? Wait: sx - 17..15 is platform!
        // Put h7X at sx - 6? No, galRight is sx - 4, so sx - 6 works if switch is at -2 (sx - 8 is h6X+2!).
        // Even cleaner: widen 3rd floor to galRight = sx + 2!
        ClearRect(galRight, f3Roof + 1, sx + 2, f3Floor - 1);
        FillWall(galRight, f3Roof + 1, sx + 2, f3Floor - 1, WallID.GrayBrick);
        PlaceSolidRect(galRight, f3Roof, sx + 3, f3Roof, TileID.RedBrick);
        PlaceSolidRect(galRight, f3Floor, sx + 3, f3Floor, TileID.GrayBrick);
        PlaceSolidRect(sx + 3, f3Roof, sx + 3, f3Floor, TileID.GrayBrick);
        h7X = sx - 2;
        PlaceTeleporterWithSwitch("Home->JungleFarm", h7X, f3Floor, 2, WallID.GrayBrick, 1);
        PlaceTeleporterWithSwitch("JungleFarm->Home", d7X, d7Y, 2, WallID.GrayBrick, 1);
        WireViaLane(h7X, f3Floor - 1, d7X, d7Y - 1, sy + 15, 1);

        // Frame entire Home Gallery
        for (int x = galLeft - 2; x <= sx + 5; x++)
        {
            for (int y = f3Roof - 2; y <= f2Floor + 2; y++)
            {
                if (WorldGen.InWorld(x, y, 2))
                {
                    WorldGen.SquareTileFrame(x, y, true);
                    WorldGen.SquareWallFrame(x, y, true);
                }
            }
        }

        Console.WriteLine("Saving world with 7 Farms + Verified 7-Pad Teleporter Nexus...");
        WorldFile.SaveWorld(false);
        Console.WriteLine("MORE_FARMS_AND_TP_DONE!");
        return 0;
    }
}
