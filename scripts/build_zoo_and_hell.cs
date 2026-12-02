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

class ZooAndHellBuilder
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

    static ushort GetWallId(string name, ushort fallback)
    {
        FieldInfo f = typeof(WallID).GetField(name, BindingFlags.Public | BindingFlags.Static);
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

    static void PlaceLeafBlob(int cx, int cy, int rx, int ry, ushort leafTile, ushort leafWall)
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
                    TMain.tile[x, y].active(true);
                    TMain.tile[x, y].type = leafTile;
                    TMain.tile[x, y].wall = leafWall;
                    TMain.tile[x, y].slope(0);
                    TMain.tile[x, y].halfBrick(false);
                }
            }
        }
    }

    static void PlaceBranch(int x1, int y1, int x2, int y2, int thickness, ushort woodTile, ushort woodWall)
    {
        int steps = Math.Max(Math.Abs(x2 - x1), Math.Abs(y2 - y1));
        if (steps == 0) return;
        for (int i = 0; i <= steps; i++)
        {
            int x = x1 + (x2 - x1) * i / steps;
            int y = y1 + (y2 - y1) * i / steps;
            PlaceSolidRect(x, y, x + thickness - 1, y + thickness - 1, woodTile);
            FillWall(x, y, x + thickness - 1, y + thickness - 1, woodWall);
        }
    }

    static void PlaceExhibitShelf(int x, int floorY, int width, ushort exhibitTileId, bool isBottleHanging)
    {
        if (isBottleHanging)
        {
            WorldGen.PlaceTile(x, floorY, exhibitTileId, mute: true, forced: true);
            return;
        }
        PlacePlatformLine(x, x + width - 1, floorY);
        WorldGen.PlaceTile(x + width / 2, floorY - 1, exhibitTileId, mute: true, forced: true);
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
            Console.WriteLine("Usage: zoo_hell_builder.exe <world_path>");
            return 1;
        }
        string worldPath = Path.GetFullPath(args[0]);
        if (!File.Exists(worldPath))
        {
            Console.WriteLine("World not found: " + worldPath);
            return 1;
        }

        Console.WriteLine("Initializing headless Terraria engine for Zoo + Underworld Castle...");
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

        ushort tileLivingWood = GetTileId("LivingWood", 191);
        ushort tileLeaf = GetTileId("LeafBlock", 192);
        ushort tileObsidianBrick = GetTileId("ObsidianBrick", 75);
        ushort tileHellstoneBrick = GetTileId("HellstoneBrick", 76);
        ushort wallLivingWood = GetWallId("LivingWood", 78);
        ushort wallLivingLeaf = GetWallId("LivingLeaf", 78);
        ushort wallObsidianBrick = GetWallId("ObsidianBrick", 20);
        ushort wallHellstoneBrick = GetWallId("HellstoneBrick", 13);

        // =========================================================================
        // PART 1: GIANT LIVING-TREE ZOO & CRITTER SANCTUARY (Right of NPC Hotel)
        // Existing NPC Hotel ends at sx + 47.
        // Hellevator sits at hx = sx + 55; Zoo Sanctuary centered at zx = sx + 94.
        // =========================================================================
        int hx = sx + 55;
        int zx = sx + 94;
        int by = sy;

        Console.WriteLine("Building Zoo Tree Sanctuary at X=" + zx + ", Y=" + by);

        // Connect walkway from NPC Hotel (sx + 48) past Hellevator to Zoo (zx + 28)
        ClearRect(sx + 48, by - 55, zx + 32, by - 1);
        PlaceSolidRect(sx + 48, by, zx + 32, by + 2, TileID.GrayBrick);
        FillWall(sx + 48, by, zx + 32, by + 2, WallID.GrayBrick);

        // Outer lush Leaf Dome (like the reference Zoo image)
        PlaceLeafBlob(zx, by - 25, 29, 24, tileLeaf, wallLivingLeaf);
        PlaceLeafBlob(zx - 16, by - 28, 16, 16, tileLeaf, wallLivingLeaf);
        PlaceLeafBlob(zx + 16, by - 28, 16, 16, tileLeaf, wallLivingLeaf);
        PlaceLeafBlob(zx, by - 36, 20, 14, tileLeaf, wallLivingLeaf);

        // Carve hollow organic interior of the Zoo Dome
        for (int x = zx - 23; x <= zx + 23; x++)
        {
            for (int y = by - 42; y <= by - 1; y++)
            {
                if (!WorldGen.InWorld(x, y, 2)) continue;
                double dx = (double)(x - zx) / 23.0;
                double dy = (double)(y - (by - 22)) / 21.0;
                if (dx * dx + dy * dy <= 1.0)
                {
                    TMain.tile[x, y].active(false);
                    TMain.tile[x, y].wall = wallLivingLeaf;
                }
            }
        }
        // Entrance tunnel into the Zoo from the left & right
        ClearRect(zx - 29, by - 4, zx + 29, by - 1);
        FillWall(zx - 29, by - 4, zx + 29, by - 1, wallLivingWood);
        WorldGen.PlaceDoor(zx - 26, by - 2, TileID.ClosedDoor);
        WorldGen.PlaceDoor(zx + 26, by - 2, TileID.ClosedDoor);

        // Central winding Living Wood Trunk & Branches inside the Zoo
        PlaceSolidRect(zx - 2, by - 38, zx + 2, by + 10, tileLivingWood);
        ClearRect(zx - 1, by - 38, zx + 1, by - 1);
        FillWall(zx - 2, by - 38, zx + 2, by - 1, wallLivingWood);
        for (int y = by - 1; y >= by - 38; y--)
        {
            WorldGen.PlaceTile(zx, y, TileID.Rope, mute: true, forced: true);
        }
        PlaceBranch(zx - 2, by - 12, zx - 19, by - 14, 2, tileLivingWood, wallLivingWood);
        PlaceBranch(zx + 2, by - 14, zx + 19, by - 16, 2, tileLivingWood, wallLivingWood);
        PlaceBranch(zx - 2, by - 24, zx - 18, by - 27, 2, tileLivingWood, wallLivingWood);
        PlaceBranch(zx + 2, by - 26, zx + 18, by - 29, 2, tileLivingWood, wallLivingWood);
        PlaceBranch(zx - 2, by - 34, zx - 14, by - 36, 2, tileLivingWood, wallLivingWood);
        PlaceBranch(zx + 2, by - 35, zx + 14, by - 37, 2, tileLivingWood, wallLivingWood);

        // Platforms across the trunk & tiers so you can climb and walk everywhere
        for (int py = by - 6; py >= by - 36; py -= 6)
        {
            PlacePlatformLine(zx - 21, zx + 21, py);
        }

        // Place 18 Critter Cages / Terrariums on wooden platform shelves!
        ushort[] cages = new ushort[]
        {
            GetTileId("DuckCage", 286),
            GetTileId("MallardDuckCage", 285),
            GetTileId("BirdCage", 287),
            GetTileId("BlueJayCage", 288),
            GetTileId("CardinalCage", 289),
            GetTileId("PenguinCage", 290),
            GetTileId("BunnyCage", 283),
            GetTileId("SquirrelCage", 284),
            GetTileId("FrogCage", 291),
            GetTileId("ScorpionCage", 292),
            GetTileId("BlackScorpionCage", 293),
            GetTileId("SnailCage", 295),
            GetTileId("GlowingSnailCage", 296),
            GetTileId("MouseCage", 297),
            GetTileId("WormCage", 298),
            GetTileId("GrasshopperCage", 299),
            GetTileId("GoldBirdCage", 361),
            GetTileId("GoldBunnyCage", 362)
        };

        int cageIdx = 0;
        int[] zooRows = new int[] { by - 7, by - 13, by - 19, by - 25, by - 31, by - 37 };
        foreach (int rowY in zooRows)
        {
            // Left side exhibit
            if (cageIdx < cages.Length)
                PlaceExhibitShelf(zx - 19, rowY, 6, cages[cageIdx++], false);
            // Mid-left exhibit
            if (cageIdx < cages.Length)
                PlaceExhibitShelf(zx - 11, rowY, 6, cages[cageIdx++], false);
            // Right side exhibit
            if (cageIdx < cages.Length)
                PlaceExhibitShelf(zx + 5, rowY, 6, cages[cageIdx++], false);
            // Far-right exhibit
            if (cageIdx < cages.Length && rowY >= by - 31)
                PlaceExhibitShelf(zx + 13, rowY, 6, cages[cageIdx++], false);
        }

        // Hanging Firefly & Lightning Bug Bottles + Butterfly Jars + Torches
        ushort fireflyBottle = GetTileId("FireflyinaBottle", 338);
        ushort lightningBottle = GetTileId("LightningBuginaBottle", 339);
        for (int bxPos = zx - 20; bxPos <= zx + 20; bxPos += 5)
        {
            WorldGen.PlaceTile(bxPos, by - 11, (bxPos % 2 == 0) ? fireflyBottle : lightningBottle, mute: true, forced: true);
            WorldGen.PlaceTile(bxPos, by - 23, (bxPos % 2 == 0) ? lightningBottle : fireflyBottle, mute: true, forced: true);
            WorldGen.PlaceTile(bxPos, by - 35, fireflyBottle, mute: true, forced: true);
        }
        WorldGen.PlaceTile(zx - 15, by - 1, TileID.Torches, mute: true, forced: true);
        WorldGen.PlaceTile(zx + 15, by - 1, TileID.Torches, mute: true, forced: true);
        WorldGen.PlaceChest(zx - 6, by - 1, TileID.Containers);
        WorldGen.PlaceChest(zx + 6, by - 1, TileID.Containers);

        // =========================================================================
        // PART 2: LIT HELLEVATOR + WATER CATCH POOL + UNDERWORLD CASTLE + 1-WAY UP TELEPORTER
        // =========================================================================
        int poolY = TMain.UnderworldLayer - 10;     // Just above Underworld so water never evaporates
        int castleFloorY = TMain.UnderworldLayer + 26;
        if (castleFloorY > TMain.maxTilesY - 35) castleFloorY = TMain.maxTilesY - 35;

        Console.WriteLine("Digging lit Hellevator at X=" + hx + " down to Y=" + castleFloorY + " (Water pool at Y=" + poolY + ")");

        // Surface Hellevator top rim & platforms (drop straight down!)
        ClearRect(hx - 2, by - 3, hx + 2, poolY - 1);
        PlacePlatformLine(hx - 2, hx + 2, by);

        for (int y = by; y < poolY; y++)
        {
            PlaceSolidRect(hx - 3, y, hx - 3, y, TileID.GrayBrick);
            PlaceSolidRect(hx + 3, y, hx + 3, y, TileID.GrayBrick);
            FillWall(hx - 2, y, hx + 2, y, WallID.GrayBrick);
            if (y % 12 == 0)
            {
                WorldGen.PlaceTile(hx - 2, y, TileID.Torches, mute: true, forced: true);
                WorldGen.PlaceTile(hx + 2, y, TileID.Torches, mute: true, forced: true);
            }
        }

        // Water Catch Basin (7 tiles deep, zero fall damage!)
        ClearRect(hx - 4, poolY - 2, hx + 6, poolY + 7);
        PlaceSolidRect(hx - 5, poolY, hx - 5, poolY + 8, TileID.GrayBrick);
        PlaceSolidRect(hx + 7, poolY, hx + 7, poolY + 8, TileID.GrayBrick);
        PlaceSolidRect(hx - 5, poolY + 8, hx + 7, poolY + 8, TileID.GrayBrick);
        FillWall(hx - 4, poolY - 2, hx + 6, poolY + 7, WallID.GrayBrick);
        for (int x = hx - 4; x <= hx + 6; x++)
        {
            for (int y = poolY + 1; y <= poolY + 7; y++)
            {
                if (!WorldGen.InWorld(x, y, 2)) continue;
                TMain.tile[x, y].liquid = 255;
                TMain.tile[x, y].liquidType(0); // Water
            }
        }
        WorldGen.PlaceTile(hx - 4, poolY - 1, TileID.Torches, mute: true, forced: true);
        WorldGen.PlaceTile(hx + 6, poolY - 1, TileID.Torches, mute: true, forced: true);

        // Side drop-through continuation from Water Basin (hx + 9..13) into Underworld Castle
        PlacePlatformLine(hx + 7, hx + 13, poolY);
        ClearRect(hx + 9, poolY + 1, hx + 13, castleFloorY - 1);
        for (int y = poolY; y < castleFloorY; y++)
        {
            PlaceSolidRect(hx + 8, y, hx + 8, y, tileObsidianBrick);
            PlaceSolidRect(hx + 14, y, hx + 14, y, tileObsidianBrick);
            FillWall(hx + 9, y, hx + 13, y, wallObsidianBrick);
            if (y % 10 == 0)
                WorldGen.PlaceTile(hx + 9, y, TileID.Torches, mute: true, forced: true);
        }

        // =========================================================================
        // PART 3: EPIC UNDERWORLD CASTLE (centered at hx, floor at castleFloorY)
        // =========================================================================
        Console.WriteLine("Building Underworld Castle at X=" + hx + ", Y=" + castleFloorY);
        int cLeft = hx - 24;
        int cRight = hx + 24;
        int cTop = castleFloorY - 20;

        // Clear castle interior & build thick Obsidian + Hellstone Brick walls/foundation
        ClearRect(cLeft - 2, cTop - 6, cRight + 2, castleFloorY + 4);
        FillWall(cLeft + 1, cTop + 1, cRight - 1, castleFloorY - 1, wallObsidianBrick);
        FillWall(hx - 8, cTop + 4, hx + 8, castleFloorY - 1, wallHellstoneBrick);

        // Floor, Roof, Battlements, Side Towers
        PlaceSolidRect(cLeft - 2, castleFloorY, cRight + 2, castleFloorY + 3, tileObsidianBrick);
        PlaceSolidRect(cLeft, cTop, cRight, cTop + 1, tileHellstoneBrick);
        // Battlements on castle roof
        for (int bxCast = cLeft; bxCast <= cRight; bxCast += 4)
        {
            PlaceSolidRect(bxCast, cTop - 2, bxCast + 1, cTop - 1, tileObsidianBrick);
        }
        // Left & Right Castle Walls + Doors
        PlaceSolidRect(cLeft, cTop, cLeft + 1, castleFloorY - 4, tileObsidianBrick);
        PlaceSolidRect(cRight - 1, cTop, cRight, castleFloorY - 4, tileObsidianBrick);
        WorldGen.PlaceDoor(cLeft, castleFloorY - 2, TileID.ClosedDoor);
        WorldGen.PlaceDoor(cRight, castleFloorY - 2, TileID.ClosedDoor);

        // Second Floor Balcony inside Underworld Castle
        int secondFloorY = castleFloorY - 9;
        PlaceSolidRect(cLeft + 2, secondFloorY, hx - 5, secondFloorY, tileObsidianBrick);
        PlaceSolidRect(hx + 5, secondFloorY, cRight - 2, secondFloorY, tileObsidianBrick);
        PlacePlatformLine(hx - 4, hx + 4, secondFloorY);
        // Drop shaft opening in roof for the side drop from the Water Basin
        ClearRect(hx + 9, cTop, hx + 13, cTop + 1);
        PlacePlatformLine(hx + 9, hx + 13, cTop);
        PlacePlatformLine(hx + 9, hx + 13, secondFloorY);

        // Furniture, Hellforge, Throne Area, Chests, Torches
        WorldGen.PlaceTile(hx - 14, castleFloorY - 1, TileID.Tables, mute: true, forced: true);
        WorldGen.PlaceTile(hx - 11, castleFloorY - 1, TileID.Chairs, mute: true, forced: true);
        WorldGen.PlaceTile(hx + 15, castleFloorY - 1, TileID.WorkBenches, mute: true, forced: true);
        WorldGen.PlaceTile(hx + 18, castleFloorY - 1, GetTileId("Hellforge", 77), mute: true, forced: true);
        for (int c = 0; c < 4; c++)
        {
            WorldGen.PlaceChest(cLeft + 4 + c * 3, secondFloorY - 1, TileID.Containers);
            WorldGen.PlaceChest(cRight - 14 + c * 3, secondFloorY - 1, TileID.Containers);
        }
        for (int tx = cLeft + 4; tx <= cRight - 4; tx += 6)
        {
            WorldGen.PlaceTile(tx, castleFloorY - 5, TileID.Torches, mute: true, forced: true);
            WorldGen.PlaceTile(tx, secondFloorY - 5, TileID.Torches, mute: true, forced: true);
        }

        // =========================================================================
        // PART 4: ONE-WAY RETURN TELEPORTER (Underworld Castle -> Surface Spawn Hub)
        // Bottom Teleporter has Pressure Plate + Switch; Top Teleporter has NONE!
        // =========================================================================
        int topTelX = hx + 6;
        int topTelY = by;
        int botTelX = hx;
        int botTelY = castleFloorY;

        // Place Top Teleporter (surface, on GrayBrick pad, NO switch/plate!)
        PlaceSolidRect(topTelX - 2, topTelY, topTelX + 2, topTelY, TileID.GrayBrick);
        WorldGen.PlaceTile(topTelX, topTelY - 1, TileID.Teleporter, mute: true, forced: true);

        // Place Bottom Teleporter (Underworld Castle center, WITH Pressure Plate!)
        WorldGen.PlaceTile(botTelX, botTelY - 1, TileID.Teleporter, mute: true, forced: true);
        WorldGen.PlaceTile(botTelX, botTelY - 2, TileID.PressurePlates, mute: true, forced: true);
        WorldGen.PlaceTile(botTelX - 3, botTelY - 2, TileID.Switches, mute: true, forced: true);

        // Wire Bottom Teleporter + Plate + Switch -> up the Hellevator wall -> Top Teleporter
        for (int x = botTelX - 3; x <= botTelX; x++)
        {
            if (WorldGen.InWorld(x, botTelY - 2, 2)) TMain.tile[x, botTelY - 2].wire(true);
            if (WorldGen.InWorld(x, botTelY - 1, 2)) TMain.tile[x, botTelY - 1].wire(true);
        }
        // Horizontal wire at castleFloorY - 1 to Hellevator right wall (hx + 3)
        for (int x = botTelX; x <= hx + 3; x++)
        {
            if (WorldGen.InWorld(x, botTelY - 1, 2)) TMain.tile[x, botTelY - 1].wire(true);
        }
        // Vertical wire straight up hx + 3 from botTelY - 1 to topTelY - 1
        for (int y = botTelY - 1; y >= topTelY - 1; y--)
        {
            if (WorldGen.InWorld(hx + 3, y, 2)) TMain.tile[hx + 3, y].wire(true);
        }
        // Horizontal wire from hx + 3 to topTelX
        for (int x = hx + 3; x <= topTelX; x++)
        {
            if (WorldGen.InWorld(x, topTelY - 1, 2)) TMain.tile[x, topTelY - 1].wire(true);
        }

        // Frame all modified regions
        for (int x = sx + 47; x <= zx + 34; x++)
        {
            for (int y = by - 58; y <= by + 12; y++)
            {
                if (WorldGen.InWorld(x, y, 2))
                {
                    WorldGen.SquareTileFrame(x, y, true);
                    WorldGen.SquareWallFrame(x, y, true);
                }
            }
        }
        for (int x = cLeft - 4; x <= cRight + 4; x++)
        {
            for (int y = cTop - 8; y <= castleFloorY + 6; y++)
            {
                if (WorldGen.InWorld(x, y, 2))
                {
                    WorldGen.SquareTileFrame(x, y, true);
                    WorldGen.SquareWallFrame(x, y, true);
                }
            }
        }

        Console.WriteLine("Saving world with Zoo Tree Sanctuary + Hellevator + Underworld Castle + Return Teleporter...");
        WorldFile.SaveWorld(false);
        Console.WriteLine("ZOO_AND_HELL_DONE!");
        return 0;
    }
}
