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

class Pro146FarmsBuilder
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

    static void UpgradeToPro146Farm(
        string name,
        int fx,
        int fy,
        ushort biomeTileLeft,
        ushort biomeTileRight,
        ushort conveyorLeftId,
        ushort conveyorRightId,
        ushort dartTrapId,
        ushort timerId,
        ushort waterCandleId,
        ushort shadowCandleId,
        ushort gnomeId)
    {
        Console.WriteLine("Upgrading [" + name + "] at (" + fx + "," + fy + ") with Conveyor Belts + Wired Auto-Collect Chests...");

        // 1. Place Conveyor Belts on BOTH 75-tile spawn runways (at fy + 2, biome stone directly underneath at fy + 3)
        // Left runway moves RIGHT -> center (ConveyorBeltRight)
        PlaceSolidRect(fx - 84, fy + 2, fx - 10, fy + 2, conveyorRightId);
        PlaceSolidRect(fx - 84, fy + 3, fx - 10, fy + 3, biomeTileLeft);
        // Right runway moves LEFT -> center (ConveyorBeltLeft)
        PlaceSolidRect(fx + 10, fy + 2, fx + 84, fy + 2, conveyorLeftId);
        PlaceSolidRect(fx + 10, fy + 3, fx + 84, fy + 3, biomeTileRight);

        // 2. Clear & rebuild center Volcano + Auto-Collect Chest Pod (fx - 9 .. fx + 9)
        // Carefully leave Teleporter at fx - 10 untouched!
        ClearRect(fx - 9, fy - 6, fx + 9, fy + 3);
        FillWall(fx - 9, fy + 2, fx + 9, fy + 3, WallID.GrayBrick);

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

        // Shallow 1-tile-thick Lava Kill Pit at fy - 3 (floor at fy - 2)
        PlaceSolidRect(fx - 3, fy - 2, fx + 3, fy - 2, TileID.GrayBrick);
        for (int x = fx - 3; x <= fx + 3; x++)
        {
            TMain.tile[x, fy - 3].active(false);
            TMain.tile[x, fy - 3].liquid = 45;
            TMain.tile[x, fy - 3].liquidType(1);
        }

        // 3. Auto-Collect AFK Pod directly below Lava Pit (fy - 1 .. fy + 1, floor at fy + 2)
        ClearRect(fx - 5, fy - 1, fx + 5, fy + 1);
        FillWall(fx - 5, fy - 1, fx + 5, fy + 1, WallID.GrayBrick);
        PlaceSolidRect(fx - 6, fy + 2, fx + 6, fy + 3, TileID.GrayBrick);
        ClearRect(fx - 6, fy - 1, fx - 6, fy + 1);
        ClearRect(fx + 6, fy - 1, fx + 6, fy + 1);
        WorldGen.PlaceDoor(fx - 6, fy, TileID.ClosedDoor);
        WorldGen.PlaceDoor(fx + 6, fy, TileID.ClosedDoor);

        // Buffs: Campfire, Water Candle, Shadow Candle, Garden Gnome
        WorldGen.PlaceTile(fx, fy + 1, TileID.Campfire, mute: true, forced: true);
        WorldGen.PlaceTile(fx - 1, fy + 1, waterCandleId, mute: true, forced: true);
        WorldGen.PlaceTile(fx + 1, fy + 1, shadowCandleId, mute: true, forced: true);
        WorldGen.PlaceTile(fx + 3, fy + 1, gnomeId, mute: true, forced: true);

        // 4 Auto-Collect Chests (within 3-4 tiles of Lava Pit -> inside 5-block vacuum radius!)
        int[] chestX = { fx - 5, fx - 3, fx + 4, fx + 5 };
        // Space chests 2 tiles wide: fx-5 (fx-5,-4), fx-3 (fx-3,-2) -> use fx-5, fx-3? Chest is 2x2!
        // Put 2 chests on left: fx-5 (occupies -5,-4) and 2 chests on right: fx+4 (occupies +4,+5)
        // That gives 2 chests (left & right) cleanly without colliding with Campfire/Candles!
        WorldGen.PlaceChest(fx - 5, fy + 1, TileID.Containers);
        WorldGen.PlaceChest(fx + 4, fy + 1, TileID.Containers);

        // ON 1-Second Timer (frameY = 18 = active!) wired to BOTH Chests (auto-vacuum!) + Dart Traps!
        WorldGen.PlaceTile(fx, fy - 1, timerId, mute: true, forced: true);
        TMain.tile[fx, fy - 1].frameX = 0;
        TMain.tile[fx, fy - 1].frameY = 18; // ON state!

        // Local Red Wire (1) connecting Timer (fx, fy-1) -> Chests (fx-5..fx-4, fx+4..fx+5 at fy+1)
        // NOTE: Teleporter is at fx - 10, so keep this wire strictly inside fx - 8 .. fx + 8 (and jump to fx-11/+11 traps at fy-1? No, skip fx-10!)
        for (int x = fx - 5; x <= fx + 5; x++)
        {
            TMain.tile[x, fy - 1].wire(true);
        }
        for (int y = fy - 1; y <= fy + 1; y++)
        {
            TMain.tile[fx - 5, y].wire(true);
            TMain.tile[fx + 4, y].wire(true);
        }

        // Frame entire upgraded farm
        for (int x = fx - 85; x <= fx + 85; x++)
        {
            for (int y = fy - 7; y <= fy + 5; y++)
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

        Console.WriteLine("Initializing headless Terraria engine for 1.4.6 Pro Conveyor + Wired Chest Farms...");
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

        ushort conveyorLeftId = GetTileId("ConveyorBeltLeft", 421);
        ushort conveyorRightId = GetTileId("ConveyorBeltRight", 422);
        ushort dartTrapId = GetTileId("Traps", 137);
        ushort timerId = GetTileId("Timers", 144);
        ushort waterCandleId = GetTileId("WaterCandle", 49);
        ushort shadowCandleId = GetTileId("ShadowCandle", 646);
        ushort gnomeId = GetTileId("GardenGnome", 567);

        ushort pearlstoneId = GetTileId("Pearlstone", 117);
        ushort crimstoneId = GetTileId("Crimstone", 203);
        ushort ebonstoneId = GetTileId("Ebonstone", 25);

        UpgradeToPro146Farm("CavernVolcano", hx + 115, cfy, TileID.Stone, TileID.Stone, conveyorLeftId, conveyorRightId, dartTrapId, timerId, waterCandleId, shadowCandleId, gnomeId);
        UpgradeToPro146Farm("HallowFarm", hx + 305, cfy, pearlstoneId, pearlstoneId, conveyorLeftId, conveyorRightId, dartTrapId, timerId, waterCandleId, shadowCandleId, gnomeId);
        UpgradeToPro146Farm("EvilSoulsFarm", hx + 495, cfy, crimstoneId, ebonstoneId, conveyorLeftId, conveyorRightId, dartTrapId, timerId, waterCandleId, shadowCandleId, gnomeId);
        UpgradeToPro146Farm("SurfaceEventArena", sx + 195, sy, TileID.GrayBrick, TileID.GrayBrick, conveyorLeftId, conveyorRightId, dartTrapId, timerId, waterCandleId, shadowCandleId, gnomeId);

        Console.WriteLine("Saving world with 1.4.6 Conveyor + Wired Auto-Collect Chest Farms...");
        WorldFile.SaveWorld(false);
        Console.WriteLine("PRO_146_FARMS_DONE!");
        return 0;
    }
}
