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

class TreeCastleBuilder
{
    const ushort TileLivingWood = 191;
    const ushort TileLeaf = 192;
    const ushort TileRedShingles = 313;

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

    static void PlaceLeafBlob(int cx, int cy, int rx, int ry, bool onlyEmpty)
    {
        for (int x = cx - rx; x <= cx + rx; x++)
        {
            for (int y = cy - ry; y <= cy + ry; y++)
            {
                if (!WorldGen.InWorld(x, y, 2)) continue;
                double dx = (double)(x - cx) / rx;
                double dy = (double)(y - cy) / ry;
                if (dx * dx + dy * dy <= 1.0)
                {
                    if (onlyEmpty && TMain.tile[x, y].active()) continue;
                    TMain.tile[x, y].active(true);
                    TMain.tile[x, y].type = TileLeaf;
                    TMain.tile[x, y].slope(0);
                    TMain.tile[x, y].halfBrick(false);
                }
            }
        }
    }

    static void PlaceBranch(int x1, int y1, int x2, int y2, int thickness)
    {
        int steps = Math.Max(Math.Abs(x2 - x1), Math.Abs(y2 - y1));
        if (steps == 0) return;
        for (int i = 0; i <= steps; i++)
        {
            int x = x1 + (x2 - x1) * i / steps;
            int y = y1 + (y2 - y1) * i / steps;
            PlaceSolidRect(x, y, x + thickness - 1, y + thickness - 1, TileLivingWood);
            FillWall(x, y, x + thickness - 1, y + thickness - 1, WallID.LivingWood);
        }
    }

    static void PlaceShingleRoof(int leftX, int rightX, int baseY, int peakHeight)
    {
        for (int h = 0; h < peakHeight; h++)
        {
            int lx = leftX + h * 2;
            int rx = rightX - h * 2;
            if (lx > rx) break;
            PlaceSolidRect(lx, baseY - h, rx, baseY - h, TileRedShingles);
        }
    }

    static void BuildTreeRoom(int leftX, int floorY, int width, int height, bool leftDoor, bool rightDoor, int roofPeak)
    {
        int rightX = leftX + width - 1;
        int roofY = floorY - height;

        ClearRect(leftX, roofY, rightX, floorY);
        FillWall(leftX + 1, roofY + 1, rightX - 1, floorY - 1, WallID.Wood);
        if (width >= 10 && height >= 6)
        {
            FillWall(leftX + 3, roofY + 2, rightX - 3, floorY - 2, WallID.Glass);
        }

        PlaceSolidRect(leftX, floorY, rightX, floorY, TileID.WoodBlock);
        PlaceSolidRect(leftX, roofY, rightX, roofY, TileID.WoodBlock);

        PlaceSolidRect(leftX, roofY, leftX, leftDoor ? floorY - 4 : floorY, TileID.WoodBlock);
        PlaceSolidRect(rightX, roofY, rightX, rightDoor ? floorY - 4 : floorY, TileID.WoodBlock);

        if (leftDoor) WorldGen.PlaceDoor(leftX, floorY - 2, TileID.ClosedDoor);
        if (rightDoor) WorldGen.PlaceDoor(rightX, floorY - 2, TileID.ClosedDoor);

        if (roofPeak > 0)
        {
            PlaceShingleRoof(leftX - 1, rightX + 1, roofY - 1, roofPeak);
        }

        WorldGen.PlaceTile(leftX + 2, roofY + 2, TileID.Torches, mute: true, forced: true);
        WorldGen.PlaceTile(rightX - 2, roofY + 2, TileID.Torches, mute: true, forced: true);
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
            Console.WriteLine("Usage: tree_castle_builder.exe <world_path>");
            return 1;
        }
        string worldPath = Path.GetFullPath(args[0]);
        if (!File.Exists(worldPath))
        {
            Console.WriteLine("World not found: " + worldPath);
            return 1;
        }

        Console.WriteLine("Initializing headless Terraria engine for Tree Castle...");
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

        // Place Tree Castle just left of the existing Starter Manor (which starts at sx - 26)
        // so the existing Manor & 12-Room NPC Hotel stay 100% intact.
        int cx = sx - 66;
        int by = sy;
        Console.WriteLine("Building Tree Castle at center X=" + cx + ", ground Y=" + by + " (Spawn X=" + sx + ")");

        // 1. Clear airspace for Tree Castle & connect walkway to Starter Manor (sx - 28)
        ClearRect(cx - 38, by - 64, sx - 29, by - 1);
        PlaceSolidRect(cx - 38, by, sx - 29, by + 2, TileID.GrayBrick);
        FillWall(cx - 38, by, sx - 29, by + 2, WallID.GrayBrick);
        for (int tx = cx - 34; tx <= sx - 32; tx += 8)
        {
            WorldGen.PlaceTile(tx, by - 1, TileID.Torches, mute: true, forced: true);
        }

        // 2. Lush Leaf Canopy (placed first so rooms & branches carve cleanly inside it)
        PlaceLeafBlob(cx, by - 46, 22, 12, false);
        PlaceLeafBlob(cx - 12, by - 50, 14, 9, false);
        PlaceLeafBlob(cx + 12, by - 49, 14, 9, false);
        PlaceLeafBlob(cx - 23, by - 31, 15, 11, false);
        PlaceLeafBlob(cx - 28, by - 21, 11, 8, false);
        PlaceLeafBlob(cx + 22, by - 28, 15, 11, false);
        PlaceLeafBlob(cx + 26, by - 19, 11, 7, false);
        PlaceLeafBlob(cx - 9, by - 14, 6, 4, false);
        PlaceLeafBlob(cx + 10, by - 13, 6, 4, false);

        // 3. Three Living Wood Trunks (anchored deep below ground)
        // Central Trunk (hollow elevator shaft with rope + platform landings + torch alcoves)
        PlaceSolidRect(cx - 3, by - 42, cx + 3, by + 16, TileLivingWood);
        ClearRect(cx - 1, by - 42, cx + 1, by - 1);
        FillWall(cx - 2, by - 42, cx + 2, by + 10, WallID.LivingWood);
        for (int y = by - 1; y >= by - 42; y--)
        {
            if (WorldGen.InWorld(cx, y, 2))
                WorldGen.PlaceTile(cx, y, TileID.Rope, mute: true, forced: true);
        }
        // Entrance archway at ground level
        ClearRect(cx - 3, by - 3, cx + 3, by - 1);
        FillWall(cx - 3, by - 3, cx + 3, by - 1, WallID.LivingWood);
        WorldGen.PlaceDoor(cx - 3, by - 2, TileID.ClosedDoor);
        WorldGen.PlaceDoor(cx + 3, by - 2, TileID.ClosedDoor);
        for (int ly = by - 6; ly >= by - 36; ly -= 6)
        {
            PlacePlatformLine(cx - 1, cx + 1, ly);
            // Decorative side lantern alcoves like the reference image
            PlaceSolidRect(cx - 5, ly - 1, cx - 4, ly, TileLivingWood);
            PlaceSolidRect(cx + 4, ly - 1, cx + 5, ly, TileLivingWood);
            WorldGen.PlaceTile(cx - 4, ly - 2, TileID.Torches, mute: true, forced: true);
            WorldGen.PlaceTile(cx + 4, ly - 2, TileID.Torches, mute: true, forced: true);
        }

        // Left & Right Side Trunks
        PlaceSolidRect(cx - 23, by - 20, cx - 21, by + 16, TileLivingWood);
        FillWall(cx - 23, by - 20, cx - 21, by + 10, WallID.LivingWood);
        PlaceSolidRect(cx + 21, by - 18, cx + 23, by + 16, TileLivingWood);
        FillWall(cx + 21, by - 18, cx + 23, by + 10, WallID.LivingWood);

        // Connecting Living Wood Branches
        PlaceBranch(cx - 3, by - 26, cx - 20, by - 22, 2);
        PlaceBranch(cx + 3, by - 26, cx + 20, by - 20, 2);
        PlaceBranch(cx - 2, by - 38, cx - 18, by - 44, 2);
        PlaceBranch(cx + 2, by - 38, cx + 16, by - 45, 2);

        // 4. Central Heart & 15-Chest Vault (cx - 11 to cx + 11, by - 39 to by - 26)
        BuildTreeRoom(cx - 11, by - 26, 23, 13, true, true, 3);
        // Open center floor shaft so rope passes straight into the vault
        ClearRect(cx - 1, by - 26, cx + 1, by - 26);
        FillWall(cx - 1, by - 26, cx + 1, by - 26, WallID.LivingWood);
        PlacePlatformLine(cx - 1, cx + 1, by - 26);
        WorldGen.PlaceTile(cx, by - 26, TileID.Rope, mute: true, forced: true);

        // 3 tiers of platform shelves holding 15 Chests!
        int[] shelfY = { by - 30, by - 33, by - 36 };
        foreach (int syShelf in shelfY)
        {
            PlacePlatformLine(cx - 9, cx - 2, syShelf);
            PlacePlatformLine(cx + 2, cx + 9, syShelf);
            for (int c = 0; c < 3; c++)
            {
                WorldGen.PlaceChest(cx - 9 + c * 3, syShelf - 1, TileID.Containers);
                WorldGen.PlaceChest(cx + 3 + c * 3, syShelf - 1, TileID.Containers);
            }
        }
        // Crafting stations on vault floor
        WorldGen.PlaceTile(cx - 8, by - 27, TileID.WorkBenches, mute: true, forced: true);
        WorldGen.PlaceTile(cx - 5, by - 27, TileID.Furnaces, mute: true, forced: true);
        WorldGen.PlaceTile(cx + 5, by - 27, TileID.Anvils, mute: true, forced: true);
        WorldGen.PlaceTile(cx + 8, by - 27, TileID.Bookcases, mute: true, forced: true);

        // 5. Left Wing Multi-Level Treehouse (cx - 34 to cx - 14)
        BuildTreeRoom(cx - 34, by - 16, 15, 7, true, true, 2);
        BuildTreeRoom(cx - 28, by - 23, 15, 7, true, true, 2);
        BuildTreeRoom(cx - 33, by - 30, 14, 7, true, false, 2);
        // Furnishings + Chests in Left Wing
        WorldGen.PlaceTile(cx - 30, by - 17, TileID.Tables, mute: true, forced: true);
        WorldGen.PlaceTile(cx - 27, by - 17, TileID.Chairs, mute: true, forced: true);
        WorldGen.PlaceChest(cx - 23, by - 17, TileID.Containers);
        WorldGen.PlaceChest(cx - 21, by - 17, TileID.Containers);

        WorldGen.PlaceTile(cx - 25, by - 24, TileID.Beds, mute: true, forced: true);
        WorldGen.PlaceChest(cx - 18, by - 24, TileID.Containers);
        WorldGen.PlaceTile(cx - 30, by - 31, TileID.Tables, mute: true, forced: true);
        WorldGen.PlaceTile(cx - 27, by - 31, TileID.Chairs, mute: true, forced: true);
        WorldGen.PlaceChest(cx - 23, by - 31, TileID.Containers);
        // Platform connections between Left Wing tiers
        PlacePlatformLine(cx - 24, cx - 21, by - 23);
        PlacePlatformLine(cx - 26, cx - 23, by - 30);

        // 6. Right Wing Multi-Level Treehouse (cx + 13 to cx + 33)
        BuildTreeRoom(cx + 15, by - 15, 16, 7, true, true, 2);
        BuildTreeRoom(cx + 13, by - 22, 16, 7, true, true, 2);
        // Furnishings + Chests in Right Wing
        WorldGen.PlaceTile(cx + 18, by - 16, TileID.Tables, mute: true, forced: true);
        WorldGen.PlaceTile(cx + 21, by - 16, TileID.Chairs, mute: true, forced: true);
        WorldGen.PlaceChest(cx + 25, by - 16, TileID.Containers);
        WorldGen.PlaceChest(cx + 27, by - 16, TileID.Containers);

        WorldGen.PlaceTile(cx + 16, by - 23, TileID.Bookcases, mute: true, forced: true);
        WorldGen.PlaceChest(cx + 21, by - 23, TileID.Containers);
        WorldGen.PlaceChest(cx + 23, by - 23, TileID.Containers);
        PlacePlatformLine(cx + 18, cx + 21, by - 22);

        // 7. Upper Canopy Lookout Suites (by - 44 to by - 51)
        BuildTreeRoom(cx - 22, by - 44, 15, 6, true, true, 2);
        WorldGen.PlaceTile(cx - 19, by - 45, TileID.Campfire, mute: true, forced: true);
        WorldGen.PlaceTile(cx - 14, by - 45, TileID.Tables, mute: true, forced: true);
        WorldGen.PlaceTile(cx - 11, by - 45, TileID.Chairs, mute: true, forced: true);
        // Wooden support stilts under left canopy balcony
        for (int syStilt = by - 43; syStilt <= by - 37; syStilt++)
        {
            PlaceSolidRect(cx - 21, syStilt, cx - 21, syStilt, TileID.WoodBlock);
            PlaceSolidRect(cx - 15, syStilt, cx - 15, syStilt, TileID.WoodBlock);
        }

        BuildTreeRoom(cx + 6, by - 47, 13, 6, true, false, 2);
        WorldGen.PlaceTile(cx + 9, by - 48, TileID.Campfire, mute: true, forced: true);
        WorldGen.PlaceChest(cx + 14, by - 48, TileID.Containers);

        // 8. Frame all placed tiles & walls
        for (int x = cx - 42; x <= sx - 28; x++)
        {
            for (int y = by - 66; y <= by + 18; y++)
            {
                if (WorldGen.InWorld(x, y, 2))
                {
                    WorldGen.SquareTileFrame(x, y, true);
                    WorldGen.SquareWallFrame(x, y, true);
                }
            }
        }

        Console.WriteLine("Saving world with Tree Castle...");
        WorldFile.SaveWorld(false);
        Console.WriteLine("TREE_CASTLE_DONE!");
        return 0;
    }
}
