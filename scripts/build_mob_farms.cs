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

class MobFarmsBuilder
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

    static void BuildVolcanoFarm(int fx, int fy, int halfWidth, bool clearTopOpen, ushort dartTrapId, ushort timerId, ushort waterCandleId)
    {
        int left = fx - halfWidth;
        int right = fx + halfWidth;

        // 1. Clear spawn box above runway & fill bottom half with player walls to block under-spawns
        ClearRect(left, fy - 42, right, fy + 24);
        if (!clearTopOpen)
        {
            // Enclose Cavern farm cleanly with GrayBrick ceiling & side walls
            PlaceSolidRect(left - 2, fy - 44, right + 2, fy - 43, TileID.GrayBrick);
            PlaceSolidRect(left - 2, fy - 44, left - 1, fy + 26, TileID.GrayBrick);
            PlaceSolidRect(right + 1, fy - 44, right + 2, fy + 26, TileID.GrayBrick);
            PlaceSolidRect(left - 2, fy + 25, right + 2, fy + 26, TileID.GrayBrick);
        }
        // Player-placed walls in the bottom half (fy + 3 .. fy + 24) prevent ALL spawns below player!
        FillWall(left, fy + 3, right, fy + 24, WallID.GrayBrick);

        // 2. Spawn Runways (left: left..fx-10, right: fx+10..right) at fy+2
        PlaceSolidRect(left, fy + 2, fx - 10, fy + 3, TileID.Stone);
        PlaceSolidRect(fx + 10, fy + 2, right, fy + 3, TileID.Stone);

        // 3. Volcano Sloped Ramp up to the Center Thin-Lava Kill Pit (fx-9 .. fx+9)
        for (int step = 0; step < 6; step++)
        {
            int lx = fx - 9 + step;
            int rx = fx + 9 - step;
            int ry = fy + 2 - step;
            PlaceSolidRect(lx, ry, lx, fy + 3, TileID.GrayBrick);
            PlaceSolidRect(rx, ry, rx, fy + 3, TileID.GrayBrick);
            // Slope outer ramp tiles so mobs walk smoothly up into the pit
            TMain.tile[lx, ry].slope(2); // top-left slope
            TMain.tile[rx, ry].slope(1); // top-right slope
        }
        // Thin-Lava Kill Pit Basin (fx - 3 .. fx + 3, floor at fy - 2, rim at fy - 3)
        PlaceSolidRect(fx - 3, fy - 2, fx + 3, fy - 1, TileID.GrayBrick);
        for (int x = fx - 3; x <= fx + 3; x++)
        {
            TMain.tile[x, fy - 3].active(false);
            TMain.tile[x, fy - 3].liquid = 45; // thin lava: kills mobs fast, NEVER burns drops!
            TMain.tile[x, fy - 3].liquidType(1);
        }

        // 4. AFK Safe Pod right under the Lava Pit (fx - 6 .. fx + 6, floor at fy + 9, ceiling at fy + 3)
        PlaceSolidRect(fx - 6, fy + 3, fx + 6, fy + 3, TileID.GrayBrick);
        PlaceSolidRect(fx - 6, fy + 9, fx + 6, fy + 10, TileID.GrayBrick);
        PlaceSolidRect(fx - 6, fy + 3, fx - 6, fy + 6, TileID.GrayBrick);
        PlaceSolidRect(fx + 6, fy + 3, fx + 6, fy + 6, TileID.GrayBrick);
        WorldGen.PlaceDoor(fx - 6, fy + 7, TileID.ClosedDoor);
        WorldGen.PlaceDoor(fx + 6, fy + 7, TileID.ClosedDoor);
        FillWall(fx - 5, fy + 4, fx + 5, fy + 8, WallID.GrayBrick);

        // AFK Pod Buffs & Storage: Water Candle, Campfire, Torches, Chair, 4 Chests
        WorldGen.PlaceTile(fx, fy + 8, TileID.Campfire, mute: true, forced: true);
        WorldGen.PlaceTile(fx - 3, fy + 8, waterCandleId, mute: true, forced: true);
        WorldGen.PlaceTile(fx + 3, fy + 8, TileID.Chairs, mute: true, forced: true);
        WorldGen.PlaceTile(fx - 4, fy + 5, TileID.Torches, mute: true, forced: true);
        WorldGen.PlaceTile(fx + 4, fy + 5, TileID.Torches, mute: true, forced: true);
        WorldGen.PlaceChest(fx - 5, fy + 8, TileID.Containers);
        WorldGen.PlaceChest(fx - 2, fy + 8, TileID.Containers);
        WorldGen.PlaceChest(fx + 2, fy + 8, TileID.Containers);
        WorldGen.PlaceChest(fx + 4, fy + 8, TileID.Containers);

        // 5. Dart Traps on both sides + 1-Second Timer + Switch in AFK Pod
        PlaceSolidRect(fx - 11, fy, fx - 11, fy, dartTrapId);
        TMain.tile[fx - 11, fy].frameX = 0; // facing right? (0 = left, 18 = right -> frameX 18 faces right)
        TMain.tile[fx - 11, fy].frameX = 18;
        PlaceSolidRect(fx + 11, fy, fx + 11, fy, dartTrapId);
        TMain.tile[fx + 11, fy].frameX = 0; // facing left

        WorldGen.PlaceTile(fx, fy + 5, timerId, mute: true, forced: true);
        // Wire timer (fx, fy+5) to left & right dart traps
        for (int y = fy; y <= fy + 5; y++)
        {
            TMain.tile[fx - 11, y].wire(true);
            TMain.tile[fx + 11, y].wire(true);
        }
        for (int x = fx - 11; x <= fx + 11; x++)
        {
            TMain.tile[x, fy + 5].wire(true);
        }

        // Frame farm region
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
            Console.WriteLine("Usage: mob_farms_builder.exe <world_path>");
            return 1;
        }
        string worldPath = Path.GetFullPath(args[0]);
        if (!File.Exists(worldPath))
        {
            Console.WriteLine("World not found: " + worldPath);
            return 1;
        }

        Console.WriteLine("Initializing headless Terraria engine for 1.4.6 Mob Farms...");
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
        int hx = sx + 55; // Existing Hellevator X

        ushort dartTrapId = GetTileId("Traps", 137);
        ushort timerId = GetTileId("Timers", 144);
        ushort waterCandleId = GetTileId("WaterCandle", 49);

        // -------------------------------------------------------------------------
        // FARM 1: CAVERN AFK ALL-BIOME VOLCANO MOB FARM (Right of Hellevator)
        // -------------------------------------------------------------------------
        int cfy = (int)((TMain.rockLayer + TMain.UnderworldLayer) / 2);
        int cfx = hx + 115; // hx+31 .. hx+199 (168 tiles wide)
        Console.WriteLine("Building 1.4.6 Cavern AFK Volcano Farm at X=" + cfx + ", Y=" + cfy);
        BuildVolcanoFarm(cfx, cfy, 84, false, dartTrapId, timerId, waterCandleId);

        // Connect Hellevator (hx + 3) to Cavern Farm AFK Pod (cfx - 6) with lit tunnel at cfy + 9
        ClearRect(hx + 3, cfy + 5, cfx - 7, cfy + 8);
        PlaceSolidRect(hx + 3, cfy + 9, cfx - 7, cfy + 10, TileID.GrayBrick);
        PlaceSolidRect(hx + 3, cfy + 4, cfx - 7, cfy + 4, TileID.GrayBrick);
        FillWall(hx + 3, cfy + 5, cfx - 7, cfy + 8, WallID.GrayBrick);
        for (int tx = hx + 6; tx <= cfx - 10; tx += 10)
        {
            WorldGen.PlaceTile(tx, cfy + 6, TileID.Torches, mute: true, forced: true);
        }
        // Platform landing inside Hellevator shaft at cfy + 9
        PlacePlatformLine(hx - 2, hx + 2, cfy + 9);

        // -------------------------------------------------------------------------
        // FARM 2: GLOWING MUSHROOM & TRUFFLE WORM FARM (Left of Hellevator at cfy)
        // -------------------------------------------------------------------------
        int mfx = hx - 55; // hx-95 .. hx-15
        Console.WriteLine("Building Glowing Mushroom & Truffle Worm Farm at X=" + mfx + ", Y=" + cfy);
        ClearRect(mfx - 40, cfy - 18, hx - 3, cfy + 10);
        PlaceSolidRect(mfx - 42, cfy - 20, hx - 3, cfy - 19, TileID.GrayBrick);
        PlaceSolidRect(mfx - 42, cfy + 9, hx - 3, cfy + 10, TileID.GrayBrick);
        PlaceSolidRect(mfx - 42, cfy - 20, mfx - 41, cfy + 10, TileID.GrayBrick);
        FillWall(mfx - 40, cfy - 18, hx - 4, cfy + 8, WallID.GrayBrick);
        // 4 Mushroom Grass Mud strips
        for (int row = 0; row < 4; row++)
        {
            int ry = cfy + 5 - (row * 5);
            PlaceSolidRect(mfx - 35, ry, hx - 12, ry, TileID.Mud);
            for (int x = mfx - 35; x <= hx - 12; x++)
            {
                TMain.tile[x, ry].type = TileID.MushroomGrass;
            }
            WorldGen.PlaceTile(mfx - 35, ry - 1, TileID.Torches, mute: true, forced: true);
            WorldGen.PlaceTile(hx - 12, ry - 1, TileID.Torches, mute: true, forced: true);
        }
        WorldGen.PlaceChest(hx - 9, cfy + 8, TileID.Containers);
        WorldGen.PlaceChest(hx - 7, cfy + 8, TileID.Containers);

        // -------------------------------------------------------------------------
        // FARM 3: SURFACE EVENT / INVASION / SLIME AFK VOLCANO ARENA (Right of Zoo)
        // Zoo ends around sx + 125; put Surface Arena at efx = sx + 195 (outside NPC zone!)
        // -------------------------------------------------------------------------
        int efx = sx + 195;
        int efy = sy;
        Console.WriteLine("Building Surface Event/Invasion Volcano Arena at X=" + efx + ", Y=" + efy);
        // Walkway from Zoo (sx + 126) to Surface Arena (efx - 52)
        ClearRect(sx + 127, efy - 12, efx - 51, efy - 1);
        PlaceSolidRect(sx + 127, efy, efx - 51, efy + 2, TileID.GrayBrick);
        FillWall(sx + 127, efy, efx - 51, efy + 2, WallID.GrayBrick);
        for (int tx = sx + 132; tx <= efx - 55; tx += 12)
        {
            WorldGen.PlaceTile(tx, efy - 1, TileID.Torches, mute: true, forced: true);
        }
        BuildVolcanoFarm(efx, efy, 50, true, dartTrapId, timerId, waterCandleId);

        Console.WriteLine("Saving world with 1.4.6 Mob Farms...");
        WorldFile.SaveWorld(false);
        Console.WriteLine("MOB_FARMS_DONE!");
        return 0;
    }
}
