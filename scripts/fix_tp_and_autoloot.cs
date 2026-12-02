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

class FixTpAndAutoLootBuilder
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
        Console.WriteLine("TP [" + label + "] at (" + padCenterX + "," + (floorY - 1) + ") tpOk=" + tpOk + " swOk=" + swOk + " color=" + wireColor);
    }

    // Upgrade any Volcano Farm's center so the AFK Pod sits ONLY 1 tile below the Thin-Lava Kill Pit
    // (items on fy-3 are within 1-2 tiles of the player's head, so 100% auto-collect without Treasure Magnet!)
    static void UpgradeVolcanoAutoLoot(int fx, int fy, ushort dartTrapId, ushort timerId, ushort waterCandleId)
    {
        // Clear old center volcano + old deep AFK pod (fx - 13 .. fx + 12, fy - 6 .. fy + 10)
        ClearRect(fx - 13, fy - 6, fx + 12, fy + 10);
        FillWall(fx - 13, fy + 2, fx + 12, fy + 10, WallID.GrayBrick);

        // Rebuild sloped volcano ramps (step 0..5 from fx-9/fx+9 up to fx-4/fx+4)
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

        // 1-tile-thick Lava Pit floor at fy - 2 (fx - 3 .. fx + 3), thin lava at fy - 3
        PlaceSolidRect(fx - 3, fy - 2, fx + 3, fy - 2, TileID.GrayBrick);
        for (int x = fx - 3; x <= fx + 3; x++)
        {
            TMain.tile[x, fy - 3].active(false);
            TMain.tile[x, fy - 3].liquid = 45;
            TMain.tile[x, fy - 3].liquidType(1);
        }

        // Auto-Collect AFK Pod: interior at fy-1 .. fy+1 (3 tiles tall), floor at fy+2!
        ClearRect(fx - 5, fy - 1, fx + 5, fy + 1);
        FillWall(fx - 5, fy - 1, fx + 5, fy + 1, WallID.GrayBrick);
        PlaceSolidRect(fx - 6, fy + 2, fx + 6, fy + 3, TileID.GrayBrick);
        // Side doors into the Auto-Collect Pod
        ClearRect(fx - 6, fy - 1, fx - 6, fy + 1);
        ClearRect(fx + 6, fy - 1, fx + 6, fy + 1);
        WorldGen.PlaceDoor(fx - 6, fy, TileID.ClosedDoor);
        WorldGen.PlaceDoor(fx + 6, fy, TileID.ClosedDoor);

        // Pod buffs & chests right at fy + 1
        WorldGen.PlaceTile(fx, fy + 1, TileID.Campfire, mute: true, forced: true);
        WorldGen.PlaceTile(fx - 3, fy + 1, waterCandleId, mute: true, forced: true);
        WorldGen.PlaceTile(fx + 3, fy + 1, TileID.Chairs, mute: true, forced: true);
        WorldGen.PlaceTile(fx - 4, fy - 1, TileID.Torches, mute: true, forced: true);
        WorldGen.PlaceTile(fx + 4, fy - 1, TileID.Torches, mute: true, forced: true);
        WorldGen.PlaceChest(fx - 5, fy + 1, TileID.Containers);
        WorldGen.PlaceChest(fx + 5, fy + 1, TileID.Containers);

        // Dart Traps + 1-Second Timer (Red wire strictly local to fx-11..fx+11 at fy..fy+4)
        PlaceSolidRect(fx - 11, fy - 1, fx - 11, fy - 1, dartTrapId);
        TMain.tile[fx - 11, fy - 1].frameX = 18;
        PlaceSolidRect(fx + 11, fy - 1, fx + 11, fy - 1, dartTrapId);
        TMain.tile[fx + 11, fy - 1].frameX = 0;
        WorldGen.PlaceTile(fx, fy - 1, timerId, mute: true, forced: true);
        for (int x = fx - 11; x <= fx + 11; x++) SetWire(x, fy - 1, 1);

        // Teleporter landing platform at fx - 12 .. fx - 7, floor = fy + 2 (1 step outside left door!)
        PlaceSolidRect(fx - 13, fy + 2, fx - 7, fy + 3, TileID.GrayBrick);
        // Step down to fy + 9 tunnel on the far left (fx - 15 .. fx - 13)
        PlacePlatformLine(fx - 16, fx - 13, fy + 2);
        PlacePlatformLine(fx - 16, fx - 13, fy + 6);

        for (int x = fx - 15; x <= fx + 13; x++)
        {
            for (int y = fy - 7; y <= fy + 10; y++)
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

        Console.WriteLine("Initializing headless Terraria engine for Teleporter Isolation + Auto-Loot Pods...");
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
        int hx = sx + 55;
        int cfy = (int)((TMain.rockLayer + TMain.UnderworldLayer) / 2);

        ushort dartTrapId = GetTileId("Traps", 137);
        ushort timerId = GetTileId("Timers", 144);
        ushort waterCandleId = GetTileId("WaterCandle", 49);

        int cfx = hx + 115;
        int cfx2 = hx + 305;
        int cfx3 = hx + 495;
        int cfx4 = hx - 185;
        int efx = sx + 195;
        int skyX = sx - 66;
        int skyY = 95;

        // 1. CLEAR ALL OLD FARM-TELEPORTER WIRES COMPLETELY (leaving Underworld Red wire at hx+3 = sx+58 intact!)
        ClearWiresRect(sx - 220, 40, sx + 54, cfy + 25);
        ClearWiresRect(sx + 60, 40, cfx3 + 100, cfy + 25);

        // 2. UPGRADE ALL 4 VOLCANO FARMS WITH 1-TILE-CEILING AUTO-COLLECT AFK PODS
        Console.WriteLine("Upgrading all 4 Volcano Farms for 100% Auto-Collect Loot...");
        UpgradeVolcanoAutoLoot(cfx, cfy, dartTrapId, timerId, waterCandleId);
        UpgradeVolcanoAutoLoot(cfx2, cfy, dartTrapId, timerId, waterCandleId);
        UpgradeVolcanoAutoLoot(cfx3, cfy, dartTrapId, timerId, waterCandleId);
        UpgradeVolcanoAutoLoot(efx, sy, dartTrapId, timerId, waterCandleId);

        // 3. REBUILD HOME TELEPORTER NEXUS WITH 100% DISJOINT WIRE PATHS
        int galLeft = sx - 28;
        int f2Floor = sy - 9;
        int f3Floor = sy - 16;
        int f3Roof = sy - 23;

        // Ensure Home Gallery walls/floors are clean
        ClearRect(galLeft + 1, f3Roof + 1, sx + 2, f2Floor - 1);
        FillWall(galLeft + 1, f3Roof + 1, sx + 2, f2Floor - 1, WallID.GrayBrick);
        PlaceSolidRect(galLeft, f3Roof, sx + 3, f3Roof, TileID.RedBrick);
        PlaceSolidRect(galLeft, f3Floor, sx + 3, f3Floor, TileID.GrayBrick);
        PlaceSolidRect(galLeft, f2Floor, sx + 3, f2Floor, TileID.GrayBrick);
        PlaceSolidRect(galLeft, f3Roof, galLeft, f2Floor - 1, TileID.GrayBrick);
        PlaceSolidRect(sx + 3, f3Roof, sx + 3, f2Floor - 1, TileID.GrayBrick);

        // Platform stairs at sx - 16 (center)
        ClearRect(sx - 17, f2Floor, sx - 15, f2Floor);
        FillWall(sx - 17, f2Floor, sx - 15, f2Floor, WallID.GrayBrick);
        PlacePlatformLine(sx - 17, sx - 15, f2Floor);
        PlacePlatformLine(sx - 17, sx - 15, f3Floor);

        // --- 7 MATHEMATICALLY DISJOINT 2-WAY TELEPORTERS ---
        // #1 SkyLake (LEFT, Red 1, yLane = sy - 24): Home(sx-8, f2) <-> Sky(skyX-21, skyY)
        int h1X = sx - 8, d1X = skyX - 21, d1Y = skyY;
        PlaceTeleporterWithSwitch("1-SkyLake", h1X, f2Floor, -2, WallID.GrayBrick, 1);
        PlaceTeleporterWithSwitch("1-SkyLake-Dest", d1X, d1Y, 2, WallID.Glass, 1);
        WireViaLane(h1X, f2Floor - 1, d1X, d1Y - 1, sy - 24, 1);

        // #2 JungleFarm (LEFT, Blue 2, yLane = sy + 5): Home(sx-25, f2) <-> Jungle(cfx4+12, cfy+15)
        int h2X = sx - 25, d2X = cfx4 + 12, d2Y = cfy + 15;
        PlaceTeleporterWithSwitch("2-Jungle", h2X, f2Floor, -2, WallID.GrayBrick, 2);
        PlaceTeleporterWithSwitch("2-Jungle-Dest", d2X, d2Y, 2, WallID.GrayBrick, 2);
        WireViaLane(h2X, f2Floor - 1, d2X, d2Y - 1, sy + 5, 2);

        // #3 MushroomFarm (SHORT RIGHT, Yellow 4, yLane = sy + 7): Home(sx-20, f2) <-> Mushroom(hx-14, cfy+9)
        int h3X = sx - 20, d3X = hx - 14, d3Y = cfy + 9;
        PlaceTeleporterWithSwitch("3-Mushroom", h3X, f2Floor, 2, WallID.GrayBrick, 4);
        PlaceTeleporterWithSwitch("3-Mushroom-Dest", d3X, d3Y, 2, WallID.GrayBrick, 4);
        WireViaLane(h3X, f2Floor - 1, d3X, d3Y - 1, sy + 7, 4);

        // #4 SurfaceEvent (RIGHT, Green 3, yLane = sy + 9): Home(sx-12, f2) <-> Surface(efx-10, sy+2)
        int h4X = sx - 12, d4X = efx - 10, d4Y = sy + 2;
        PlaceTeleporterWithSwitch("4-SurfaceEvent", h4X, f2Floor, -2, WallID.GrayBrick, 3);
        PlaceTeleporterWithSwitch("4-SurfaceEvent-Dest", d4X, d4Y, -2, WallID.GrayBrick, 3);
        WireViaLane(h4X, f2Floor - 1, d4X, d4Y - 1, sy + 9, 3);

        // #5 CavernVolcano (RIGHT, Blue 2, yLane = sy + 11): Home(sx-4, f2) <-> Cavern(cfx-10, cfy+2)
        int h5X = sx - 4, d5X = cfx - 10, d5Y = cfy + 2;
        PlaceTeleporterWithSwitch("5-CavernVolcano", h5X, f2Floor, 2, WallID.GrayBrick, 2);
        PlaceTeleporterWithSwitch("5-CavernVolcano-Dest", d5X, d5Y, -2, WallID.GrayBrick, 2);
        WireViaLane(h5X, f2Floor - 1, d5X, d5Y - 1, sy + 11, 2);

        // #6 HallowFarm (RIGHT, Green 3, yLane = sy + 13): Home(sx-23, f3) <-> Hallow(cfx2-10, cfy+2)
        int h6X = sx - 23, d6X = cfx2 - 10, d6Y = cfy + 2;
        PlaceTeleporterWithSwitch("6-Hallow", h6X, f3Floor, 2, WallID.GrayBrick, 3);
        PlaceTeleporterWithSwitch("6-Hallow-Dest", d6X, d6Y, -2, WallID.GrayBrick, 3);
        WireViaLane(h6X, f3Floor - 1, d6X, d6Y - 1, sy + 13, 3);

        // #7 EvilSouls (RIGHT OVERHEAD, Yellow 4, yLane = sy - 24): Home(sx-2, f3) <-> Evil(cfx3-10, cfy+2)
        int h7X = sx - 2, d7X = cfx3 - 10, d7Y = cfy + 2;
        PlaceTeleporterWithSwitch("7-EvilSouls", h7X, f3Floor, 2, WallID.GrayBrick, 4);
        PlaceTeleporterWithSwitch("7-EvilSouls-Dest", d7X, d7Y, -2, WallID.GrayBrick, 4);
        WireViaLane(h7X, f3Floor - 1, d7X, d7Y - 1, sy - 24, 4);

        // Frame Home Gallery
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

        Console.WriteLine("Saving world with 7 Disjoint Teleporters + Auto-Loot AFK Pods...");
        WorldFile.SaveWorld(false);
        Console.WriteLine("FIX_TP_AND_AUTOLOOT_DONE!");
        return 0;
    }
}
