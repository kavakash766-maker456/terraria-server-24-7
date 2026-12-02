using System;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using Terraria;
using Terraria.ID;
using Terraria.IO;
using Terraria.Utilities;
using TMain = Terraria.Main;

class StarterBaseBuilder
{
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

    static void PlaceSolidLine(int x1, int y1, int x2, int y2, ushort tileType)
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

        ClearRect(leftX + 1, roofY + 1, rightX - 1, floorY - 1);
        FillWall(leftX + 1, roofY + 1, rightX - 1, floorY - 1, WallID.Wood);
        FillWall(leftX + 3, roofY + 2, rightX - 3, floorY - 2, WallID.Glass);

        PlaceSolidLine(leftX, floorY, rightX, floorY, TileID.WoodBlock);
        PlaceSolidLine(leftX, roofY, rightX, roofY, TileID.WoodBlock);

        PlaceSolidLine(leftX, roofY, leftX, hasLeftDoor ? floorY - 4 : floorY, TileID.WoodBlock);
        PlaceSolidLine(rightX, roofY, rightX, hasRightDoor ? floorY - 4 : floorY, TileID.WoodBlock);

        if (hasLeftDoor) WorldGen.PlaceDoor(leftX, floorY - 2, TileID.ClosedDoor);
        if (hasRightDoor) WorldGen.PlaceDoor(rightX, floorY - 2, TileID.ClosedDoor);

        int midX = leftX + width / 2;
        WorldGen.PlaceTile(midX, floorY - 1, TileID.Tables, mute: true, forced: true);
        WorldGen.PlaceTile(midX - 2, floorY - 1, TileID.Chairs, mute: true, forced: true);
        WorldGen.PlaceTile(leftX + 2, roofY + 2, TileID.Torches, mute: true, forced: true);
        WorldGen.PlaceTile(rightX - 2, roofY + 2, TileID.Torches, mute: true, forced: true);
    }

    static Assembly _terraAsm = null;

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
            Console.WriteLine("Usage: base_builder.exe <world_path>");
            return 1;
        }
        string worldPath = Path.GetFullPath(args[0]);
        if (!File.Exists(worldPath))
        {
            Console.WriteLine("World not found: " + worldPath);
            return 1;
        }

        Console.WriteLine("Initializing headless Terraria engine...");
        TMain.dedServ = true;
        TMain.rand = new UnifiedRandom();
        try { Lang.InitializeLegacyLocalization(); } catch (Exception ex) { Console.WriteLine("Lang note: " + ex.Message); }

        TMain m = new TMain();
        try
        {
            m.Initialize();
            Console.WriteLine("Main.Initialize OK");
        }
        catch (Exception ex)
        {
            Console.WriteLine("Main.Initialize ERR: " + ex.ToString());
            try { Terraria.ID.ContentSamples.Initialize(); } catch {}
            MethodInfo initAlmost = typeof(TMain).GetMethod("Initialize_AlmostEverything", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (initAlmost != null)
            {
                try { initAlmost.Invoke(m, null); Console.WriteLine("Initialize_AlmostEverything OK"); }
                catch (Exception ex2) { Console.WriteLine("InitAlmost ERR: " + (ex2.InnerException != null ? ex2.InnerException.ToString() : ex2.ToString())); }
            }
        }

        Console.WriteLine("Loading Terraria 1.4.6.1 world: " + worldPath + " (tile!=null: " + (TMain.tile != null) + ", maxTilesX=" + TMain.maxTilesX + ")");
        TMain.ActiveWorldFileData = WorldFile.GetAllMetadata(worldPath, false);
        WorldFile.LoadWorld();
        if (WorldGen.loadFailed)
        {
            Console.WriteLine("Failed to load world. statusText=" + TMain.statusText);
            return 2;
        }

        int sx = TMain.spawnTileX;
        int sy = TMain.spawnTileY;
        Console.WriteLine("Spawn located at X=" + sx + ", Y=" + sy);

        // 1. Level Spawn Courtyard & Foundation (sx - 28 to sx + 48)
        ClearRect(sx - 28, sy - 26, sx + 48, sy - 1);
        PlaceSolidLine(sx - 28, sy, sx + 48, sy + 2, TileID.GrayBrick);
        FillWall(sx - 28, sy, sx + 48, sy + 2, WallID.GrayBrick);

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
                if (floor > 0)
                {
                    PlacePlatformLine(rx + 2, rx + 4, floorY);
                }
            }
        }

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
