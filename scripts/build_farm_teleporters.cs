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

class FarmTeleportersBuilder
{
    static Assembly _terraAsm = null;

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

    static void WireLine(int x1, int y1, int x2, int y2, int color)
    {
        int sx = x1 < x2 ? 1 : -1;
        for (int x = x1; x != x2 + sx; x += sx) SetWire(x, y1, color);
        int sy = y1 < y2 ? 1 : -1;
        for (int y = y1; y != y2 + sy; y += sy) SetWire(x2, y, color);
    }

    static void PlaceTeleporterWithSwitch(int padCenterX, int floorY, int switchOffsetX, int wireColor)
    {
        PlaceSolidRect(padCenterX - 2, floorY, padCenterX + 2, floorY, TileID.GrayBrick);
        ClearRect(padCenterX - 1, floorY - 2, padCenterX + 1, floorY - 1);
        WorldGen.PlaceTile(padCenterX, floorY - 1, TileID.Teleporter, mute: true, forced: true);
        int swX = padCenterX + switchOffsetX;
        int swY = floorY - 2;
        WorldGen.PlaceTile(swX, swY, TileID.Switches, mute: true, forced: true);
        WireLine(swX, swY, padCenterX, floorY - 1, wireColor);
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
            Console.WriteLine("Usage: farm_teleporters_builder.exe <world_path>");
            return 1;
        }
        string worldPath = Path.GetFullPath(args[0]);
        if (!File.Exists(worldPath))
        {
            Console.WriteLine("World not found: " + worldPath);
            return 1;
        }

        Console.WriteLine("Initializing headless Terraria engine for Home Farm Teleporters...");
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

        // =========================================================================
        // HOME TELEPORTER GALLERY ON TOP OF STARTER MANOR (sx - 27 .. sx - 5, floor at sy - 9)
        // Existing Manor roof is at sy - 8 / sy - 9. We add a 2nd story Teleporter Room
        // with a platform opening in the Manor roof at sx - 16 so you just jump up!
        // =========================================================================
        int galLeft = sx - 27;
        int galRight = sx - 5;
        int galFloor = sy - 9;
        int galRoof = sy - 16;

        Console.WriteLine("Building Home Teleporter Gallery above Starter Manor at X=" + galLeft + ".." + galRight + ", Y=" + galFloor);
        ClearRect(galLeft + 1, galRoof + 1, galRight - 1, galFloor - 1);
        FillWall(galLeft + 1, galRoof + 1, galRight - 1, galFloor - 1, WallID.GrayBrick);
        FillWall(galLeft + 3, galRoof + 2, galRight - 3, galFloor - 3, WallID.Glass);
        PlaceSolidRect(galLeft, galRoof, galRight, galRoof, TileID.RedBrick);
        PlaceSolidRect(galLeft - 1, galRoof - 1, galRight + 1, galRoof - 1, TileID.RedBrick);
        PlaceSolidRect(galLeft, galRoof, galLeft, galFloor - 1, TileID.GrayBrick);
        PlaceSolidRect(galRight, galRoof, galRight, galFloor - 1, TileID.GrayBrick);

        // Platform opening in Manor roof (sx - 17 .. sx - 15) + exterior platforms on right side
        ClearRect(sx - 17, galFloor, sx - 15, galFloor + 1);
        FillWall(sx - 17, galFloor, sx - 15, galFloor + 1, WallID.GrayBrick);
        PlacePlatformLine(sx - 17, sx - 15, galFloor);
        PlacePlatformLine(sx - 5, sx - 2, galFloor);
        WorldGen.PlaceTile(galLeft + 2, galRoof + 2, TileID.Torches, mute: true, forced: true);
        WorldGen.PlaceTile(galRight - 2, galRoof + 2, TileID.Torches, mute: true, forced: true);

        // 1. RED WIRE (1): Home Pad #1 (sx - 23) <-> Cavern AFK Volcano Farm (cfx - 10, cfy + 9)
        int h1X = sx - 23;
        int cfx = hx + 115;
        int f1X = cfx - 10;
        int f1Y = cfy + 9;
        PlaceTeleporterWithSwitch(h1X, galFloor, -2, 1);
        PlaceTeleporterWithSwitch(f1X, f1Y, -2, 1);
        WireLine(h1X, galFloor - 1, f1X, f1Y - 1, 1);

        // 2. BLUE WIRE (2): Home Pad #2 (sx - 16? No, sx - 16 is platform! Put #2 at sx - 12 and #3 at sx - 8?
        // Let's space cleanly: #1 at sx - 23, Platform at sx - 18..sx - 16, #2 at sx - 13, #3 at sx - 8!
        // Re-centering Platform opening to sx - 19 .. sx - 17 so #2 at sx - 13 and #3 at sx - 8 have room!)
        ClearRect(sx - 19, galFloor, sx - 17, galFloor + 1);
        FillWall(sx - 19, galFloor, sx - 17, galFloor + 1, WallID.GrayBrick);
        PlacePlatformLine(sx - 19, sx - 17, galFloor);
        PlaceSolidRect(sx - 16, galFloor, sx - 15, galFloor, TileID.GrayBrick);

        int h2X = sx - 13;
        int f2X = hx - 14;
        int f2Y = cfy + 9;
        PlaceTeleporterWithSwitch(h2X, galFloor, 2, 2);
        PlaceTeleporterWithSwitch(f2X, f2Y, 2, 2);
        WireLine(h2X, galFloor - 1, f2X, f2Y - 1, 2);

        // 3. GREEN WIRE (3): Home Pad #3 (sx - 8) <-> Surface Event Volcano Arena (efx - 10, sy + 9)
        int h3X = sx - 8;
        int efx = sx + 195;
        int f3X = efx - 10;
        int f3Y = sy + 9;
        // Make sure Surface Arena left entrance has a floor pad at f3X, f3Y
        PlaceSolidRect(f3X - 3, f3Y, efx - 7, f3Y, TileID.GrayBrick);
        ClearRect(f3X - 3, f3Y - 4, efx - 7, f3Y - 1);
        FillWall(f3X - 3, f3Y - 4, efx - 7, f3Y - 1, WallID.GrayBrick);
        PlaceTeleporterWithSwitch(h3X, galFloor, 2, 3);
        PlaceTeleporterWithSwitch(f3X, f3Y, -2, 3);
        WireLine(h3X, galFloor - 1, f3X, f3Y - 1, 3);

        // Frame modified Home Gallery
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

        Console.WriteLine("Saving world with 2-way Home <-> Farm Teleporters...");
        WorldFile.SaveWorld(false);
        Console.WriteLine("FARM_TELEPORTERS_DONE!");
        return 0;
    }
}
