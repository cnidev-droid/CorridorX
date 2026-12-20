using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace CorridorX
{
    public class Raycaster
    {
        public const int ScreenWidth = 800;
        public const int ScreenHeight = 600;

        private const int TextureSize = 64;

        private WriteableBitmap bitmap;
        private byte[] pixels;

        // Player position
        private double playerX = 3.5;
        private double playerY = 3.5;
        private double playerAngle = 0;

        private double fieldOfView = Math.PI / 3.0;

        //New level elivator
        public bool LevelCompleted { get; private set; } = false;
        public bool IsSecretExit { get; private set; } = false;
        private System.Media.SoundPlayer sndSwitch;

        // 64x64 map from MAPTEMP.WL1
        private int[,] map;
        private ushort[,] rawFloorCode;

        // All wall textures from VSWAP.WL1 (format: B, G, R, A in row order)
        private byte[][] textures;

        //Pushwalls
        private bool[,] isPushWall;

        // Permit for the pushwall currently sliding
        private bool pushActive = false;
        private int pushX, pushY;          // Current cell in map[,]
        private int pushDirX, pushDirY;    // Direction (-1, 0, or 1)
        private double pushProgress = 0.0; // How far it has slid into the next cell (0.0 .. 1.0)
        private int pushStepsLeft = 0;     // Antal rutor kvar att flytta (startar på 2)

        //Things to pick up
        private class SpriteInstance
        {
            public double X;
            public double Y;
            public int SpriteIndex;
            public int BaseSpriteIndex;
            public int ObjectId;
            public double DistanceSq;

            // AI-permission for enemies
            public bool IsAlert = false;
            public int AttackCooldown = 60;
            public int ShootAnimTimer = 0;
            public int DeathAnimTimer = 0;

            public int WalkAnimTimer = 0;   // counts the steps
            public double MoveDirX = 0;     // current direction of move X
            public double MoveDirY = 0;     // current direction of move Y
            public int MoveStepsLeft = 0;   // how many frames left in this direction
        }

        private byte[][] spriteTextures;
        private List<SpriteInstance> sprites = new List<SpriteInstance>();
        private double[] zBuffer = new double[ScreenWidth];

        // Player status and inventory
        public int Health { get; set; } = 100;
        public int Ammo { get; set; } = 8;
        public int Score { get; private set; } = 0;
        public bool HasMachineGun { get; private set; } = false;
        public bool HasChaingun { get; private set; } = false;
        // Weapons & Shooting
        public int CurrentWeapon { get; private set; } = 2; // 1 = Knife, 2 = Pistol, 3 = Mashine gun, 4 = Gatling Gun
        private int weaponAnimFrame = 0;  // 0 = idle, 1 = aim, 2 = fire/muzzle flash, 3 = recoil
        private int weaponAnimTimer = 0;
        private System.Media.SoundPlayer sndPistol;
        private System.Media.SoundPlayer sndEnemyDie;
        public bool HasGoldKey { get; private set; } = false;
        public bool HasSilverKey { get; private set; } = false;

        // Short messages on the screen / in the window title when you pick something up
        public string LastPickupMessage { get; private set; } = string.Empty;

        //New sounds
        private System.Media.SoundPlayer sndGuardAlert;   // 0: "Achtung!" / "ah gard"
        private System.Media.SoundPlayer sndDogBark;      // 2: Hundskall
        private System.Media.SoundPlayer sndDogDie;       // 25 or 43: Dog dieing
        private System.Media.SoundPlayer sndDoorOpen;     // 8 or 3: Door open
        private System.Media.SoundPlayer sndDoorClose;    // 9 or 28: Door closing
        private System.Media.SoundPlayer sndMachineGun;   // 20 or 23: Mashine gn / Gatling
        private System.Media.SoundPlayer sndSsAlert;      // 18: SS-soldier's exclamation ("Schutzstaffel!" / "voti")
        private System.Media.SoundPlayer sndSsDie;        // 17 eller 26: SS-soldier dieing

        System.Media.SoundPlayer sndKnife;

        //Sounds
        private System.Media.SoundPlayer sndTreasure;
        private System.Media.SoundPlayer sndHealth;
        private System.Media.SoundPlayer sndWeapon;
        private System.Media.SoundPlayer sndDoor;
        private System.Media.SoundPlayer sndPushWall;
        private List<System.Media.SoundPlayer> vswapSounds;

        private byte[][] weaponSprites;

        private int pendingEnemyDieTimer = 0;
        private int pendingEnemyDieType = 0;

        //Gards
        private int damageFlashTimer = 0;
        private System.Media.SoundPlayer sndEnemyShoot;
        private System.Media.SoundPlayer sndPlayerHurt;
        private Random aiRandom = new Random();

        //Lives
        public int ExtraLivesGained { get; private set; } = 0;
        public int ConsumeExtraLives()
        {
            int gained = ExtraLivesGained;
            ExtraLivesGained = 0;
            return gained;
        }

        public Raycaster(string mapHeadPath, string mapTempPath, string vswapPath, int levelIndex = 0)
        {

            vswapSounds = VSwapLoader.LoadSounds(vswapPath);

            //New sounds
            // The player's weapon
            sndKnife = VSwapLoader.CreateKnifeSwishSound(); // Knifeswisch (is not in VSWAP.WL1)
            sndPistol = vswapSounds.Count > 13 ? vswapSounds[13] : VSwapLoader.CreateSynthPickupSound(380, 55, 110);
            sndMachineGun = vswapSounds.Count > 20 ? vswapSounds[20] : sndPistol;

            // The enemies' shots & shouts
            sndEnemyShoot = vswapSounds.Count > 12 ? vswapSounds[12] : sndPistol;
            sndGuardAlert = vswapSounds.Count > 0 ? vswapSounds[0] : null;
            sndSsAlert = vswapSounds.Count > 18 ? vswapSounds[18] : sndGuardAlert;
            sndDogBark = vswapSounds.Count > 2 ? vswapSounds[2] : null;

            // Enemies' death sounds (randomize or choose by enemy type!)
            sndEnemyDie = vswapSounds.Count > 1 ? vswapSounds[1] : VSwapLoader.CreateSynthPickupSound(260, 85, 280);
            sndSsDie = vswapSounds.Count > 17 ? vswapSounds[17] : sndEnemyDie;
            sndDogDie = vswapSounds.Count > 43 ? vswapSounds[43] : sndEnemyDie;

            // Doors, push wall & elevator lever
            sndDoorOpen = vswapSounds.Count > 8 ? vswapSounds[8] : null;
            sndDoorClose = vswapSounds.Count > 9 ? vswapSounds[9] : sndDoorOpen;
            sndPushWall = vswapSounds.Count > 30 ? vswapSounds[30] : VSwapLoader.CreateSynthPickupSound(95, 65, 450); // 30: knarr/muller
            sndSwitch = vswapSounds.Count > 29 ? vswapSounds[29] : VSwapLoader.CreateSynthPickupSound(520, 780, 160); // 29: knapp

            sndTreasure = VSwapLoader.CreateSynthPickupSound(660, 1180, 120); // Light-colored coin/treasure hoard
            sndHealth = VSwapLoader.CreateSynthPickupSound(440, 660, 110);  // Soft, resonant sound
            sndWeapon = vswapSounds.Count > 11
                    ? vswapSounds[45] // Sound 45 ("clicking sound" – classic weapon/ammo sound!)
                    : VSwapLoader.CreateSynthPickupSound(220, 520, 140);
            sndPlayerHurt = vswapSounds.Count > 0 ? vswapSounds[26] : VSwapLoader.CreateSynthPickupSound(150, 45, 160);

            /*
            // Klassiska retro-pling för olika föremål
            sndTreasure = VSwapLoader.CreateSynthPickupSound(660, 1180, 120); // Ljust mynt-/skattpling
            sndHealth = VSwapLoader.CreateSynthPickupSound(440, 660, 110);  // Mjukt häls ljud
            sndWeapon = VSwapLoader.CreateSynthPickupSound(220, 520, 140);  // Kraftfullt vapen-/ammoljud
            sndDoor = vswapSounds.Count > 1 ? vswapSounds[1] : VSwapLoader.CreateSynthPickupSound(140, 110, 180);
            // Lågfrekvent, dovt muller under 450 ms medan väggen glider bakåt
            sndPushWall = VSwapLoader.CreateSynthPickupSound(95, 65, 450);
            sndPistol = vswapSounds.Count > 0 ? vswapSounds[13] : VSwapLoader.CreateSynthPickupSound(320, 75, 130);
            //sndPistol = VSwapLoader.CreateSynthPickupSound(380, 55, 110);
            sndEnemyShoot = vswapSounds.Count > 0 ? vswapSounds[12] : VSwapLoader.CreateSynthPickupSound(280, 60, 100);
            sndEnemyDie = vswapSounds.Count > 0 ? vswapSounds[25] : VSwapLoader.CreateSynthPickupSound(260, 85, 280);
            sndPlayerHurt = vswapSounds.Count > 0 ? vswapSounds[26] : VSwapLoader.CreateSynthPickupSound(150, 45, 160);
            sndSwitch = vswapSounds.Count > 0 ? vswapSounds[29] : VSwapLoader.CreateSynthPickupSound(520, 780, 160);
            */


            bitmap = new WriteableBitmap(
                ScreenWidth,
                ScreenHeight,
                96,
                96,
                PixelFormats.Bgr32,
                null);

            pixels = new byte[ScreenWidth * ScreenHeight * 4];

            //CreateWeaponSprites();

            //CreateTextures();
            LoadWolfTextures(vswapPath);
            LoadWolfMap(mapHeadPath, mapTempPath, levelIndex);
        }

        public WriteableBitmap Bitmap
        {
            get { return bitmap; }
        }




        //*********************************
        // Load wall textures from VSWAP.WL1
        //*********************************
        private void LoadWolfTextures(string vswapPath)
        {
            List<int[]> rawWalls = VSwapLoader.LoadWallTextures(vswapPath);
            textures = new byte[rawWalls.Count][];

            for (int i = 0; i < rawWalls.Count; i++)
            {
                byte[] tex = new byte[TextureSize * TextureSize * 4];
                int[] src = rawWalls[i];

                for (int y = 0; y < TextureSize; y++)
                {
                    for (int x = 0; x < TextureSize; x++)
                    {
                        // VSWAP is column-oriented (x * 64 + y); your raycaster is row-oriented (y * 64 + x)
                        int argb = src[x * TextureSize + y];
                        int dstIndex = (y * TextureSize + x) * 4;

                        tex[dstIndex] = (byte)(argb & 0xFF);             // B
                        tex[dstIndex + 1] = (byte)((argb >> 8) & 0xFF);  // G
                        tex[dstIndex + 2] = (byte)((argb >> 16) & 0xFF); // R
                        tex[dstIndex + 3] = 255;                         // A
                    }
                }

                textures[i] = tex;
            }

            List<int[]> rawSprites = VSwapLoader.LoadSprites(vswapPath);
            spriteTextures = new byte[rawSprites.Count][];

            for (int i = 0; i < rawSprites.Count; i++)
            {
                byte[] tex = new byte[TextureSize * TextureSize * 4];
                int[] src = rawSprites[i];

                for (int p = 0; p < TextureSize * TextureSize; p++)
                {
                    int argb = src[p];
                    int dstIndex = p * 4;

                    tex[dstIndex] = (byte)(argb & 0xFF);             // B
                    tex[dstIndex + 1] = (byte)((argb >> 8) & 0xFF);  // G
                    tex[dstIndex + 2] = (byte)((argb >> 16) & 0xFF); // R
                    tex[dstIndex + 3] = (byte)((argb >> 24) & 0xFF); // A (0 = transparent, 255 = solid)
                }

                spriteTextures[i] = tex;
            }
        }

        private double[,] doorOpen;
        private bool[,] doorOpening;
        //*********************************
        // Load map and starting position
        //*********************************
        private void LoadWolfMap(string mapHeadPath, string mapTempPath, int levelIndex)
        {
            List<WolfMap> maps = WolfMapLoader.LoadAllMaps(mapHeadPath, mapTempPath);
            WolfMap level = maps[levelIndex];

            sprites.Clear();

            map = new int[level.Width, level.Height];
            rawFloorCode = new ushort[level.Width, level.Height];

            doorOpen = new double[level.Width, level.Height];
            doorOpening = new bool[level.Width, level.Height];
            isPushWall = new bool[level.Width, level.Height];

            System.Diagnostics.Debug.WriteLine($"Antal sprite-texturer i VSWAP: {spriteTextures.Length}");

            for (int y = 0; y < level.Height; y++)
            {
                for (int x = 0; x < level.Width; x++)
                {
                    ushort wallId = level.Walls[x, y];
                    ushort objId = level.Objects[x, y];

                    rawFloorCode[x, y] = wallId; // <-- Save the original value for each cell

                    // Store wall ID (1..63) or door (90..101); floor codes (>= 106) become 0 (empty)
                    if ((wallId >= 1 && wallId <= 63) || (wallId >= 90 && wallId <= 101))
                        map[x, y] = wallId;
                    else
                        map[x, y] = 0;

                    // Pushwall-mark
                    if (objId == 98 && wallId >= 1 && wallId <= 63)
                    {
                        isPushWall[x, y] = true;
                    }

                    // Find the player's starting position (19 = North, 20 = East, 21 = South, 22 = West)
                    if (objId >= 19 && objId <= 22)
                    {
                        playerX = x + 0.5;
                        playerY = y + 0.5;

                        if (objId == 19) playerAngle = -Math.PI / 2.0;      // North
                        else if (objId == 20) playerAngle = 0.0;            // East
                        else if (objId == 21) playerAngle = Math.PI / 2.0;  // South
                        else if (objId == 22) playerAngle = Math.PI;        // West
                    }

                    // 1. Static decorations & pickups (ID 23..70 -> sprite index 0..47 in VSWAP.WL1 v1.0)
                    if (objId >= 23 && objId <= 70)
                    {
                        int spriteIdx = objId - 23;
                        if (spriteIdx >= 0 && spriteIdx < spriteTextures.Length)
                        {
                            sprites.Add(new SpriteInstance
                            {
                                X = x + 0.5,
                                Y = y + 0.5,
                                SpriteIndex = spriteIdx,
                                ObjectId = objId
                            });
                        }
                    }
                    // 2. All enemies on the level (ID >= 108 in MAPTEMP.WL1)
                    else if (objId >= 108)
                    {
                        int enemySprite = 49; // Standard: Brown Guard (index 49..56)

                        // Dogs (ID 134..141, 170..177, 206..213 -> index 95..102)
                        if ((objId >= 134 && objId <= 141) ||
                            (objId >= 170 && objId <= 177) ||
                            (objId >= 206 && objId <= 213))
                        {
                            enemySprite = 98;
                        }
                        // Blue SS Soldiers (ID 126..133, 162..169, 198..205 -> index 137..144)
                        else if ((objId >= 126 && objId <= 133) ||
                                 (objId >= 162 && objId <= 169) ||
                                 (objId >= 198 && objId <= 205))
                        {
                            enemySprite = 137;
                        }
                        // Hans Grosse (Boss på E1M9, ID 214 -> index 175)
                        else if (objId == 214)
                        {
                            enemySprite = 175;
                        }

                        if (enemySprite < spriteTextures.Length)
                        {
                            sprites.Add(new SpriteInstance
                            {
                                X = x + 0.5,
                                Y = y + 0.5,
                                SpriteIndex = enemySprite,
                                BaseSpriteIndex = enemySprite,
                                ObjectId = objId,
                                AttackCooldown = aiRandom.Next(30, 80)
                            });
                        }
                    }
                }
            }
        }

        public void UpdatePickups()
        {
            const double pickupRadiusSq = 0.6 * 0.6;

            for (int i = sprites.Count - 1; i >= 0; i--)
            {
                SpriteInstance sp = sprites[i];
                if ((sp.ObjectId < 23 || sp.ObjectId > 70) && sp.ObjectId != 99)
                    continue;

                double dx = playerX - sp.X;
                double dy = playerY - sp.Y;
                if (dx * dx + dy * dy > pickupRadiusSq)
                    continue;

                bool pickedUp = false;

                switch (sp.ObjectId)
                {
                    // Keys
                    case 43:
                        HasGoldKey = true;
                        LastPickupMessage = "Picked up the Golden Key!";
                        pickedUp = true;
                        break;
                    case 44:
                        HasSilverKey = true;
                        LastPickupMessage = "Picked up the Silver Key!";
                        pickedUp = true;
                        break;

                    // Food & First Aid (only picked up if Health < 100)
                    case 29: // Dogfood
                        if (Health < 100)
                        {
                            Health = Math.Min(100, Health + 4);
                            LastPickupMessage = "Ate dog food (+4 HP)";
                            pickedUp = true;
                        }
                        break;
                    case 47: // Plate of food
                        if (Health < 100)
                        {
                            Health = Math.Min(100, Health + 10);
                            LastPickupMessage = "Ate food (+10 HP)";
                            pickedUp = true;
                        }
                        break;
                    case 48: // First aid kit
                        if (Health < 100)
                        {
                            Health = Math.Min(100, Health + 25);
                            LastPickupMessage = "Picked up First Aid (+25 HP)";
                            pickedUp = true;
                        }
                        break;
                    case 57: // Blue sphere (1-UP / +100 HP)
                        Health = 100;
                        Score += 1000;
                        if(ExtraLivesGained<9)
                        {
                            ExtraLivesGained++;
                        }
                        LastPickupMessage = "Extra life! Full health!";
                        pickedUp = true;
                        break;

                    // Ammunition & Weapons
                    case 49: // Ammunition box
                        if (Ammo < 99)
                        {
                            Ammo = Math.Min(99, Ammo + 8);
                            LastPickupMessage = "Picked up ammunition (+8 rounds)";
                            pickedUp = true;
                        }
                        break;
                    case 50: // Machine Gun (Kulspruta)
                        HasMachineGun = true;
                        Ammo = Math.Min(99, Ammo + 6);
                        LastPickupMessage = "Find mashinegun! (+6 skott)";
                        CurrentWeapon = 3;
                        pickedUp = true;
                        break;
                    case 51: // Chaingun (Gatling Gun)
                        HasChaingun = true;
                        Ammo = Math.Min(99, Ammo + 6);
                        LastPickupMessage = "Find Gatling Gun! (+6 skott)";
                        CurrentWeapon = 4;
                        pickedUp = true;
                        break;

                    // Skatter (Poäng)
                    case 52: // Kors
                        Score += 100;
                        LastPickupMessage = "Picked up Cross (+100 points)";
                        pickedUp = true;
                        break;
                    case 53: // Bägare
                        Score += 500;
                        LastPickupMessage = "Picked up a Golden Chalice (+500 points)";
                        pickedUp = true;
                        break;
                    case 54: // Skattkista
                        Score += 1000;
                        LastPickupMessage = "Picked up Treasure Chest (+1000 points)";
                        pickedUp = true;
                        break;
                    case 55: // Krona
                        Score += 5000;
                        LastPickupMessage = "Plockade upp Kungakrona (+5000 points)";
                        pickedUp = true;
                        break;
                    case 99: // Dropped ammunition magazine from a guard (+4 skott)
                        if (Ammo < 99)
                        {
                            Ammo = Math.Min(99, Ammo + 4);
                            LastPickupMessage = "Picked up the guard's ammunition (+4 skott)";
                            pickedUp = true;
                        }
                        break;
                }

                if (pickedUp)
                {
                    sprites.RemoveAt(i);

                    if (sp.ObjectId >= 52 && sp.ObjectId <= 55)
                        sndTreasure.Play(); // Treasures (cross, chalice, chest, crown)
                    else if (sp.ObjectId == 49 || sp.ObjectId == 50 || sp.ObjectId == 51 || sp.ObjectId == 99)
                        sndWeapon.Play();   // Ammo & vapen
                    else
                        sndHealth.Play();   // Food, first aid & keys
                }
            }
        }
        private void DrawMinimap()
        {
            int scale = 3; // 64 * 3 = 192x192 pixels in the top-left corner
            int stride = ScreenWidth * 4;
            int mapW = map.GetLength(0);
            int mapH = map.GetLength(1);

            for (int my = 0; my < mapH; my++)
            {
                for (int mx = 0; mx < mapW; mx++)
                {
                    byte r = 20, g = 20, b = 20;

                    if (isPushWall[mx, my])
                    {
                        // Yellow = Secret push wall!
                        r = 255; g = 220; b = 0;
                    }
                    else if (map[mx, my] >= 90 && map[mx, my] <= 101)
                    {
                        // Blue = Door
                        r = 50; g = 50; b = 255;
                    }
                    else if (map[mx, my] > 0)
                    {
                        // Gray = Standard wall
                        r = 140; g = 140; b = 140;
                    }

                    // Draw a 3x3 square for each cell
                    for (int py = 0; py < scale; py++)
                    {
                        for (int px = 0; px < scale; px++)
                        {
                            int idx = (my * scale + py) * stride + (mx * scale + px) * 4;
                            pixels[idx] = b;
                            pixels[idx + 1] = g;
                            pixels[idx + 2] = r;
                            pixels[idx + 3] = 255;
                        }
                    }
                }
            }

            for (int i = 0; i < sprites.Count; i++)
            {
                int objId = sprites[i].ObjectId;

                // Optional: skip dead bodies (24) and standard decorations (23..42)
                if (objId == 24 || (objId >= 23 && objId <= 42))
                    continue;

                byte b = 0, g = 255, r = 0; // Standard: Green (supplies, health, ammo, weapons)

                if (objId >= 108)
                {
                    // Living enemies (guards, dogs, SS soldiers): Red!
                    b = 40;
                    g = 40;
                    r = 255;
                }
                else if (objId == 43 || objId == 44)
                {
                    // Keys: Light blue / Cyan
                    b = 255;
                    g = 220;
                    r = 0;
                }

                int sx = (int)(sprites[i].X * scale);
                int sy = (int)(sprites[i].Y * scale);
                if (sx >= 0 && sx < ScreenWidth - 1 && sy >= 0 && sy < ScreenHeight - 1)
                {
                    for (int py = 0; py < 2; py++)
                    {
                        for (int px = 0; px < 2; px++)
                        {
                            int idx = (sy + py) * stride + (sx + px) * 4;
                            pixels[idx] = b;
                            pixels[idx + 1] = g;
                            pixels[idx + 2] = r;
                            pixels[idx + 3] = 255;
                        }
                    }
                }
            }

            // Draw the player as a red 3x3 dot
            int pScreenX = (int)(playerX * scale);
            int pScreenY = (int)(playerY * scale);
            for (int py = -1; py <= 1; py++)
            {
                for (int px = -1; px <= 1; px++)
                {
                    int sx = pScreenX + px;
                    int sy = pScreenY + py;
                    if (sx >= 0 && sx < ScreenWidth && sy >= 0 && sy < ScreenHeight)
                    {
                        int idx = sy * stride + sx * 4;
                        pixels[idx] = 0;
                        pixels[idx + 1] = 0;
                        pixels[idx + 2] = 255;
                        pixels[idx + 3] = 255;
                    }
                }
            }
        }

        //*********************************
        // Render game view
        //*********************************
        public void Render()
        {
            int stride = ScreenWidth * 4;

            // Ceiling and floor (classic Wolf3D shades)
            for (int y = 0; y < ScreenHeight; y++)
            {
                byte r, g, b;
                if (y < ScreenHeight / 2)
                {
                    // Dark gray roof
                    r = 56; g = 56; b = 56;
                }
                else
                {
                    // Medium gray floor
                    r = 112; g = 112; b = 112;
                }

                for (int x = 0; x < ScreenWidth; x++)
                {
                    int index = y * stride + x * 4;
                    pixels[index] = b;
                    pixels[index + 1] = g;
                    pixels[index + 2] = r;
                    pixels[index + 3] = 255;
                }
            }

            int mapWidth = map.GetLength(0);
            int mapHeight = map.GetLength(1);

            // One ray per screen column
            for (int x = 0; x < ScreenWidth; x++)
            {
                double cameraX = 2.0 * x / ScreenWidth - 1.0;
                double rayAngle = playerAngle + cameraX * fieldOfView / 2.0;

                double rayDirX = Math.Cos(rayAngle);
                double rayDirY = Math.Sin(rayAngle);

                int mapX = (int)playerX;
                int mapY = (int)playerY;

                double deltaDistX = Math.Abs(1.0 / rayDirX);
                double deltaDistY = Math.Abs(1.0 / rayDirY);

                int stepX;
                int stepY;
                double sideDistX;
                double sideDistY;

                if (rayDirX < 0)
                {
                    stepX = -1;
                    sideDistX = (playerX - mapX) * deltaDistX;
                }
                else
                {
                    stepX = 1;
                    sideDistX = (mapX + 1.0 - playerX) * deltaDistX;
                }

                if (rayDirY < 0)
                {
                    stepY = -1;
                    sideDistY = (playerY - mapY) * deltaDistY;
                }
                else
                {
                    stepY = 1;
                    sideDistY = (mapY + 1.0 - playerY) * deltaDistY;
                }

                int side = 0;
                bool hit = false;
                int wallId = 1;

                // DDA ray traversal
                while (!hit)
                {
                    if (sideDistX < sideDistY)
                    {
                        sideDistX += deltaDistX;
                        mapX += stepX;
                        side = 0;
                    }
                    else
                    {
                        sideDistY += deltaDistY;
                        mapY += stepY;
                        side = 1;
                    }

                    if (mapX < 0 || mapX >= mapWidth || mapY < 0 || mapY >= mapHeight)
                    {
                        hit = true;
                        wallId = 1;
                    }
                    else if (map[mapX, mapY] >= 90 && map[mapX, mapY] <= 101)
                    {
                        // Door-squar: check how open it is
                        double openAmount = doorOpen[mapX, mapY];
                        if (openAmount < 1.0)
                        {
                            // Calculate where the beam intersects the door
                            double dist = (side == 0)
                                ? (mapX - playerX + (1 - stepX) / 2.0) / rayDirX
                                : (mapY - playerY + (1 - stepY) / 2.0) / rayDirY;

                            double hitPos = (side == 0)
                                ? playerY + dist * rayDirY
                                : playerX + dist * rayDirX;
                            hitPos -= Math.Floor(hitPos);

                            // Is the beam strikes the part of the door that is still closed?
                            if (hitPos >= openAmount)
                            {
                                hit = true;
                                wallId = map[mapX, mapY];
                            }
                        }
                    }
                    else if (pushActive && mapX == pushX && mapY == pushY)
                    {
                        // Pushwall that is sliding inward
                        double dist = (side == 0)
                            ? (mapX - playerX + (1 - stepX) / 2.0 + pushDirX * pushProgress) / rayDirX
                            : (mapY - playerY + (1 - stepY) / 2.0 + pushDirY * pushProgress) / rayDirY;

                        if (dist > 0)
                        {
                            hit = true;
                            wallId = map[mapX, mapY];
                        }
                    }
                    else if (map[mapX, mapY] > 0) // <-- Without this, all ordinary walls become invisible!
                    {
                        hit = true;
                        wallId = map[mapX, mapY];
                    }
                }

                // Calculate the distance and the height of the wall on the screen
                double perpWallDist = (side == 0)
                    ? (mapX - playerX + (1 - stepX) / 2.0) / rayDirX
                    : (mapY - playerY + (1 - stepY) / 2.0) / rayDirY;

                if (perpWallDist <= 0.0001)
                    perpWallDist = 0.0001;

                if (pushActive && mapX == pushX && mapY == pushY)
                {
                    perpWallDist = (side == 0)
                        ? (mapX - playerX + (1 - stepX) / 2.0 + pushDirX * pushProgress) / rayDirX
                        : (mapY - playerY + (1 - stepY) / 2.0 + pushDirY * pushProgress) / rayDirY;
                    if (perpWallDist <= 0.0001) perpWallDist = 0.0001;
                }

                zBuffer[x] = perpWallDist;

                int lineHeight = (int)(ScreenHeight / perpWallDist);

                int drawStart = -lineHeight / 2 + ScreenHeight / 2;
                if (drawStart < 0) drawStart = 0;

                int drawEnd = lineHeight / 2 + ScreenHeight / 2;
                if (drawEnd >= ScreenHeight) drawEnd = ScreenHeight - 1;

                // Calculate exactly where on the wall the beam struck. (0.0 .. 1.0)
                double wallX = (side == 0)
                    ? playerY + perpWallDist * rayDirY
                    : playerX + perpWallDist * rayDirX;
                wallX -= Math.Floor(wallX);

                if (wallId >= 90 && wallId <= 101 && mapX >= 0 && mapX < mapWidth && mapY >= 0 && mapY < mapHeight)
                {
                    wallX -= doorOpen[mapX, mapY];
                }

                int texX = (int)(wallX * TextureSize);
                if (side == 0 && rayDirX > 0) texX = TextureSize - texX - 1;
                if (side == 1 && rayDirY < 0) texX = TextureSize - texX - 1;

                // Select the correct texture in VSWAP:
                // Standard walls (1..63): light texture when side==0, dark when side==1
                int texIndex;
                if (wallId >= 90 && wallId <= 101)
                {
                    // In the shareware version, VSWAP.WL1, the door textures are located at indices 98–105:
                    // 90–91 = standard door (indices 98–99)
                    // 92–93 = gold door     (indices 104–105)
                    // 94–95 = silver door   (indices 104–105)
                    // 100–101 = elevator door (indices 102–103)
                    int doorPair = (wallId - 90) / 2;
                    int baseDoorTex = 98;

                    if (doorPair == 1 || doorPair == 2) // Locked key-operated doors (92-95)
                        baseDoorTex = 104;
                    else if (doorPair == 5)             // Elevator door (100-101)
                        baseDoorTex = 102;

                    texIndex = Math.Min(baseDoorTex + side, textures.Length - 1);
                }
                else
                {
                    texIndex = (wallId - 1) * 2 + side;
                }

                if (texIndex < 0 || texIndex >= textures.Length)
                    texIndex = 0;

                byte[] currentTex = textures[texIndex];

                double step = 1.0 * TextureSize / lineHeight;
                double texPos = (drawStart - ScreenHeight / 2 + lineHeight / 2) * step;


                for (int y = drawStart; y <= drawEnd; y++)
                {
                    int texY = (int)texPos & (TextureSize - 1);
                    texPos += step;

                    int srcIndex = (texY * TextureSize + texX) * 4;

                    int dstIndex = y * stride + x * 4;
                    pixels[dstIndex] = currentTex[srcIndex];
                    pixels[dstIndex + 1] = currentTex[srcIndex + 1];
                    pixels[dstIndex + 2] = currentTex[srcIndex + 2];
                    pixels[dstIndex + 3] = 255;
                }
            }

            RenderSprites();
            DrawWeapon();
            // Red screen flash when the player get hurt
            if (damageFlashTimer > 0 || Health <= 0)
            {
                for (int i = 0; i < pixels.Length; i += 4)
                {
                    // Increase the red channel (index + 2 in Bgr32) and attenuate the blue/green channels.
                    pixels[i] = (byte)(pixels[i] / 2);
                    pixels[i + 1] = (byte)(pixels[i + 1] / 2);
                    pixels[i + 2] = (byte)Math.Min(255, pixels[i + 2] + 110);
                }
            }
            DrawMinimap();

            // Update bitmap
            bitmap.WritePixels(
                new Int32Rect(
                    0, 0,
                    ScreenWidth,
                    ScreenHeight),
                pixels,
                stride,
                0);


        }

        private void RenderSprites()
        {
            if (spriteTextures == null || sprites.Count == 0)
                return;

            // Calculate the distance to each sprite and sort with the farthest one first
            for (int i = 0; i < sprites.Count; i++)
            {
                double dx = playerX - sprites[i].X;
                double dy = playerY - sprites[i].Y;
                sprites[i].DistanceSq = dx * dx + dy * dy;
            }
            sprites.Sort((a, b) => b.DistanceSq.CompareTo(a.DistanceSq));

            // Camera vectors (matches fieldOfView = Math.PI / 3.0)
            double dirX = Math.Cos(playerAngle);
            double dirY = Math.Sin(playerAngle);
            double fovScale = Math.Tan(fieldOfView / 2.0);
            double planeX = -dirY * fovScale;
            double planeY = dirX * fovScale;

            double invDet = 1.0 / (planeX * dirY - dirX * planeY);
            int stride = ScreenWidth * 4;

            for (int i = 0; i < sprites.Count; i++)
            {
                SpriteInstance sp = sprites[i];
                double spriteX = sp.X - playerX;
                double spriteY = sp.Y - playerY;

                // Transform to the camera's coordinate system
                double transformX = invDet * (dirY * spriteX - dirX * spriteY);
                double transformY = invDet * (-planeY * spriteX + planeX * spriteY);

                if (transformY <= 0.1)
                    continue; // Behind the camera

                int spriteScreenX = (int)((ScreenWidth / 2.0) * (1.0 + transformX / transformY));

                int spriteHeight = Math.Abs((int)(ScreenHeight / transformY));
                int drawStartY = -spriteHeight / 2 + ScreenHeight / 2;
                if (drawStartY < 0) drawStartY = 0;
                int drawEndY = spriteHeight / 2 + ScreenHeight / 2;
                if (drawEndY >= ScreenHeight) drawEndY = ScreenHeight - 1;

                int spriteWidth = Math.Abs((int)(ScreenHeight / transformY));
                int drawStartX = -spriteWidth / 2 + spriteScreenX;
                if (drawStartX < 0) drawStartX = 0;
                int drawEndX = spriteWidth / 2 + spriteScreenX;
                if (drawEndX >= ScreenWidth) drawEndX = ScreenWidth - 1;

                byte[] tex = spriteTextures[sp.SpriteIndex];

                for (int stripe = drawStartX; stripe < drawEndX; stripe++)
                {
                    // Only draw if the spirit is in front of the wall in this column
                    if (transformY >= zBuffer[stripe])
                        continue;

                    int texX = (int)((stripe - (-spriteWidth / 2 + spriteScreenX)) * TextureSize / (double)spriteWidth);
                    if (texX < 0 || texX >= TextureSize)
                        continue;

                    for (int y = drawStartY; y < drawEndY; y++)
                    {
                        int d = y * 256 - ScreenHeight * 128 + spriteHeight * 128;
                        int texY = ((d * TextureSize) / spriteHeight) / 256;
                        if (texY < 0 || texY >= TextureSize)
                            continue;

                        int srcIdx = (texY * TextureSize + texX) * 4;

                        // Skip transparent pixels (Alpha == 0)
                        if (tex[srcIdx + 3] == 0)
                            continue;

                        int dstIdx = y * stride + stripe * 4;
                        pixels[dstIdx] = tex[srcIdx];
                        pixels[dstIdx + 1] = tex[srcIdx + 1];
                        pixels[dstIdx + 2] = tex[srcIdx + 2];
                        pixels[dstIdx + 3] = 255;
                    }
                }
            }
        }

        public void UpdateEnemies()
        {
            if (damageFlashTimer > 0)
                damageFlashTimer--;

            for (int i = 0; i < sprites.Count; i++)
            {
                SpriteInstance sp = sprites[i];

                // 1. Play the death animation (89 -> 90 -> 91 -> 92) for fallen guards
                if (sp.DeathAnimTimer > 0)
                {
                    sp.DeathAnimTimer--;
                    int[] frames = GetDeathFrames(sp.BaseSpriteIndex);
                    int totalDuration = frames.Length * 5;
                    int step = (totalDuration - sp.DeathAnimTimer) / 5;
                    if (step >= frames.Length)
                        step = frames.Length - 1;

                    sp.SpriteIndex = Math.Min(frames[step], spriteTextures.Length - 1);
                    continue;
                }

                // Skip the other dead bodies and decorations
                if (sp.ObjectId < 108 || Health <= 0)
                    continue;

                // 2. Shooting animation in progress: first aiming (image 96), then firing (image 97)
                if (sp.ShootAnimTimer > 0)
                {
                    sp.ShootAnimTimer--;

                    if (sp.ShootAnimTimer == 8)
                    {
                        // The moment of the shot itself! Switch from aiming (96) to muzzle flash (97)
                        //sp.SpriteIndex = Math.Min(sp.BaseSpriteIndex + 48, spriteTextures.Length - 1); // Bild 97
                        int[] attackFrames = GetAttackFrames(sp.BaseSpriteIndex);
                        sp.SpriteIndex = Math.Min(attackFrames[1], spriteTextures.Length - 1);

                        //sndEnemyShoot.Play();
                        if (sp.BaseSpriteIndex == 95)
                            sndDogBark?.Play();           // Sound 2: The dog barks/bites
                        else
                            sndEnemyShoot?.Play();

                        if (HasLineOfSight(sp.X, sp.Y, playerX, playerY))
                        {
                            double dist = Math.Sqrt((playerX - sp.X) * (playerX - sp.X) + (playerY - sp.Y) * (playerY - sp.Y));
                            double hitChance = Math.Max(0.20, 0.85 - (dist * 0.06));

                            if (aiRandom.NextDouble() < hitChance)
                            {
                                int damage = aiRandom.Next(6, 18);
                                Health = Math.Max(0, Health - damage);
                                damageFlashTimer = 8;
                                LastPickupMessage = $"Hit! (-{damage} HP)";
                                sndPlayerHurt.Play();
                                if (Health == 0)
                                    LastPickupMessage = "You died! Press R to start over.";
                            }
                        }
                    }
                    else if (sp.ShootAnimTimer == 0)
                    {
                        // Return to regular standing gard (49)
                        sp.SpriteIndex = sp.BaseSpriteIndex;
                    }
                    continue;
                }

                double dx = playerX - sp.X;
                double dy = playerY - sp.Y;
                double distSq = dx * dx + dy * dy;

                // 3. The guard wakes up when you come within sight
                if (!sp.IsAlert)
                {
                    if (distSq < 12.0 * 12.0 && HasLineOfSight(sp.X, sp.Y, playerX, playerY))
                    {
                        sp.IsAlert = true;
                        sp.AttackCooldown = aiRandom.Next(25, 50);

                        // Play discovery call!
                        if (sp.BaseSpriteIndex == 98)
                            sndDogBark?.Play();       // Sound 2: Dog bark
                        else if (sp.BaseSpriteIndex == 137)
                            sndSsAlert?.Play();       // Sound 18: SS soldier
                        else
                            sndGuardAlert?.Play();    // Sound 0: "Achtung!"
                    }
                    continue;
                }

                // 4. Move the guard while he waits to fire again!
                if (sp.AttackCooldown > 0)
                {
                    sp.AttackCooldown--;

                    // Choose a new walking direction toward the player (or diagonally to the side) approximately every 35 frames.
                    if (sp.MoveStepsLeft <= 0)
                    {
                        double dist = Math.Sqrt(distSq);
                        if (dist > 0.01)
                        {
                            double toPlayerX = dx / dist;
                            double toPlayerY = dy / dist;

                            // Randomly introduce a zigzag angle (+/- 35 degrees) so that the guards spread out
                            double spread = (aiRandom.NextDouble() - 0.5) * 1.2;
                            double cos = Math.Cos(spread);
                            double sin = Math.Sin(spread);

                            sp.MoveDirX = toPlayerX * cos - toPlayerY * sin;
                            sp.MoveDirY = toPlayerX * sin + toPlayerY * cos;
                            sp.MoveStepsLeft = aiRandom.Next(25, 45);
                        }
                    }

                    // Move the guard if the path ahead is clear (sliding along walls)
                    const double enemySpeed = 0.035;
                    double nextX = sp.X + sp.MoveDirX * enemySpeed;
                    double nextY = sp.Y + sp.MoveDirY * enemySpeed;
                    bool moved = false;

                    if (CanEnemyMoveTo(nextX, sp.Y))
                    {
                        sp.X = nextX;
                        moved = true;
                    }
                    if (CanEnemyMoveTo(sp.X, nextY))
                    {
                        sp.Y = nextY;
                        moved = true;
                    }

                    sp.MoveStepsLeft--;

                    // Animate the footsteps (4 steg: +8, +16, +24, +32 -> bild 57, 65, 73, 81 i v1.0)
                    if (moved)
                    {
                        sp.WalkAnimTimer++;
                        //int walkFrame = (sp.WalkAnimTimer / 7) % 4; // Switch legs every 7th frame
                        //int walkOffset = 8 + (walkFrame * 8);       // Ger 8, 16, 24, 32
                        //sp.SpriteIndex = Math.Min(sp.BaseSpriteIndex + walkOffset, spriteTextures.Length - 1);
                        int[] walkFrames = GetWalkFrames(sp.BaseSpriteIndex);
                        int walkFrame = (sp.WalkAnimTimer / 7) % walkFrames.Length;// Switch legs every 7th frame
                        sp.SpriteIndex = Math.Min(walkFrames[walkFrame], spriteTextures.Length - 1);
                    }
                    else
                    {
                        // Blocked by wall -> choose new direction in the next frame
                        sp.MoveStepsLeft = 0;
                        sp.SpriteIndex = sp.BaseSpriteIndex;
                    }

                    continue;
                }

                if (sp.BaseSpriteIndex == 95 && distSq > 1.4 * 1.4)
                {
                    sp.AttackCooldown = 5; // Keep running closer to the player!
                    continue;
                }
                // 5. Pause and initiate a shooting attack when AttackCooldown reaches 0!
                if (HasLineOfSight(sp.X, sp.Y, playerX, playerY))
                {
                    //sp.SpriteIndex = Math.Min(sp.BaseSpriteIndex + 47, spriteTextures.Length - 1); // Bild 96 (siktar)
                    // The dog must be close (within 1.4 squares) to bite!
                    if (sp.BaseSpriteIndex == 98 && distSq > 1.4 * 1.4)
                    {
                        sp.AttackCooldown = 5;
                        continue;
                    }

                    // ---> HERE (Part 1: when the attack begins) <---
                    int[] attackFrames = GetAttackFrames(sp.BaseSpriteIndex);
                    // For the dog (3 images: 134, 135, 136), we use the last image (136 = the bite!); for the guard, we use image 97:
                    sp.SpriteIndex = Math.Min(attackFrames[attackFrames.Length - 1], spriteTextures.Length - 1);

                    sp.ShootAnimTimer = 18;
                    sp.AttackCooldown = aiRandom.Next(60, 100);
                }
                else
                {
                    // The player is around a corner – keep chasing for a little longer
                    sp.AttackCooldown = 30;
                }
            }
        }
        private int[] GetWalkFrames(int baseSprite)
        {
            if (baseSprite == 98)
                return new int[] { 98, 106, 114, 122 }; // Dog runs straight ahead (4 steps in 98..129)

            if (baseSprite == 137)
                return new int[] { 145, 153, 161, 169 }; // SS soldier walks straight ahead

            return new int[] { 57, 65, 73, 81 };        // Brown soldier moves straight ahead (4 steps in 49..88)
        }

        private int[] GetAttackFrames(int baseSprite)
        {
            if (baseSprite == 98)
                return new int[] { 134, 135, 136 };     // Dog: jumps/growls (134->135) -> bites (136)

            if (baseSprite == 137)
                return new int[] { 181, 182 };          // SS soldier: aims (181) -> shoots (182)

            return new int[] { 96, 97 };                // Brown soldier: aims (96) -> shoots (97)
        }
        private int[] GetDeathFrames(int baseSprite)
        {
            if (baseSprite == 98)
                return new int[] { 130, 131, 132, 133 }; // Dog dies (130..133)

            if (baseSprite == 137)
                return new int[] { 177, 178, 179, 180 }; // SS-soldier dies

            return new int[] { 89, 90, 91, 92, 94 };     // Brun soldier dies (ends flat on the floor on 94)
        }

        private bool HasLineOfSight(double x1, double y1, double x2, double y2)
        {
            double dx = x2 - x1;
            double dy = y2 - y1;
            double dist = Math.Sqrt(dx * dx + dy * dy);
            if (dist < 0.1)
                return true;

            int steps = (int)(dist / 0.2);
            double stepX = dx / steps;
            double stepY = dy / steps;

            double curX = x1;
            double curY = y1;

            for (int i = 0; i < steps; i++)
            {
                curX += stepX;
                curY += stepY;

                int mx = (int)curX;
                int my = (int)curY;

                if (mx < 0 || mx >= map.GetLength(0) || my < 0 || my >= map.GetLength(1))
                    return false;

                int tile = map[mx, my];
                if (tile >= 1 && tile <= 63)
                    return false; // Blocked by wall

                if (tile >= 90 && tile <= 101 && doorOpen[mx, my] < 0.75)
                    return false; // Blocked by a closed door
            }

            return true;
        }

        //*********************************
        // Player movement
        //*********************************
        public void Move(double amount)
        {
            double newX =
                playerX + Math.Cos(playerAngle) * amount;

            double newY =
                playerY + Math.Sin(playerAngle) * amount;

            if (map[(int)playerY, (int)newX] == 0)
                playerX = newX;

            if (map[(int)newY, (int)playerX] == 0)
                playerY = newY;
        }

        //*********************************
        // Player rotation
        //*********************************
        public void Rotate(double amount)
        {
            playerAngle += amount;
        }

        private const double PlayerRadius = 0.25;

        // Call these from your keyboard handling / game-loop
        public void MoveForward(double speed)
        {
            double dx = Math.Cos(playerAngle) * speed;
            double dy = Math.Sin(playerAngle) * speed;
            TryMove(dx, dy);
        }

        public void MoveBackward(double speed)
        {
            double dx = -Math.Cos(playerAngle) * speed;
            double dy = -Math.Sin(playerAngle) * speed;
            TryMove(dx, dy);
        }

        public void TurnLeft(double rotSpeed)
        {
            playerAngle -= rotSpeed;
        }

        public void TurnRight(double rotSpeed)
        {
            playerAngle += rotSpeed;
        }

        private void TryMove(double dx, double dy)
        {
            // Test X-movement separately (provides smooth gliding along walls)
            if (IsWalkable(playerX + dx, playerY))
            {
                playerX += dx;
            }

            // Test Y-motion separately
            if (IsWalkable(playerX, playerY + dy))
            {
                playerY += dy;
            }
        }

        private bool IsWalkable(double targetX, double targetY)
        {
            // Check all four corners of the player's hit-box (radius 0.25)
            return IsTileEmpty((int)(targetX - PlayerRadius), (int)(targetY - PlayerRadius))
                && IsTileEmpty((int)(targetX + PlayerRadius), (int)(targetY - PlayerRadius))
                && IsTileEmpty((int)(targetX - PlayerRadius), (int)(targetY + PlayerRadius))
                && IsTileEmpty((int)(targetX + PlayerRadius), (int)(targetY + PlayerRadius));
        }

        private bool IsTileEmpty(int x, int y)
        {
            if (x < 0 || x >= map.GetLength(0) || y < 0 || y >= map.GetLength(1))
                return false;

            int id = map[x, y];

            // Go through the door if it is at least 75% open
            if (id >= 90 && id <= 101)
                return doorOpen[x, y] >= 0.75;

            return id == 0;
        }

        public void Interact()
        {
            double[] distances = new double[] { 0.75, 1.0, 1.25 };

            foreach (double dist in distances)
            {
                int checkX = (int)(playerX + Math.Cos(playerAngle) * dist);
                int checkY = (int)(playerY + Math.Sin(playerAngle) * dist);

                if (checkX < 0 || checkX >= map.GetLength(0) || checkY < 0 || checkY >= map.GetLength(1))
                    continue;

                int id = map[checkX, checkY];

                // Print what you are looking at to the Visual Studio Output window!
                //System.Diagnostics.Debug.WriteLine($"Space vid ({checkX}, {checkY}): WallID={id}, IsPushWall={isPushWall[checkX, checkY]}");

                // 0. Elevator lever (Exit-switch, wallId == 21 i MAPTEMP.WL1)
                if (id == 21)
                {
                    sndSwitch.Play();
                    LevelCompleted = true;

                    // Check if the player is in a secret elevator room (floor code 107 at the player's tile)
                    // -> if so, jump to the secret level (Floor 10 / index 9), just like in the original!
                    int px = (int)playerX;
                    int py = (int)playerY;
                    if (px >= 0 && px < map.GetLength(0) && py >= 0 && py < map.GetLength(1))
                    {
                        // In Wolf3D, floor code 107 (0x6B) leads to the secret level (E1M9 / index 8)
                        IsSecretExit = (rawFloorCode[px, py] == 107);
                    }
                    return;
                }
                // 1. Standard door
                if (id >= 90 && id <= 101)
                {
                    if ((id == 92 || id == 93) && !HasGoldKey) return; 
                    if ((id == 94 || id == 95) && !HasSilverKey) return;

                    //sndDoor.Play();
                    if (doorOpening[checkX, checkY])
                        sndDoorClose?.Play(); // Sound 9: Door closing
                    else
                        sndDoorOpen?.Play();  // Sound 8: Door open

                    doorOpening[checkX, checkY] = !doorOpening[checkX, checkY];
                    return;
                }

                // 2. Pushwall (if no one else is already on the move)
                if (!pushActive && isPushWall[checkX, checkY] && id >= 1 && id <= 63)
                {
                    // Determine which of the four cardinal directions (N, S, E, W) the player is facing most of the time
                    double dx = Math.Cos(playerAngle);
                    double dy = Math.Sin(playerAngle);

                    int dirX = 0, dirY = 0;
                    if (Math.Abs(dx) > Math.Abs(dy))
                        dirX = dx > 0 ? 1 : -1;
                    else
                        dirY = dy > 0 ? 1 : -1;

                    // Check that the space behind is empty
                    int nextX = checkX + dirX;
                    int nextY = checkY + dirY;
                    if (nextX >= 0 && nextX < map.GetLength(0) && nextY >= 0 && nextY < map.GetLength(1) && map[nextX, nextY] == 0)
                    {
                        isPushWall[checkX, checkY] = false; // Can only be activated once
                        pushActive = true;
                        pushX = checkX;
                        pushY = checkY;
                        pushDirX = dirX;
                        pushDirY = dirY;
                        pushProgress = 0.0;
                        pushStepsLeft = 2; // Wolf3D always moves pushwalls 2 tiles

                        sndPushWall.Play();
                    }
                    return;
                }
            }
        }

        //To move to the next floor/level
        public void CopyStatsFrom(Raycaster previous)
        {
            this.Health = previous.Health;
            this.Ammo = previous.Ammo;
            this.HasMachineGun = previous.HasMachineGun;
            this.HasChaingun = previous.HasChaingun;
            this.CurrentWeapon = previous.CurrentWeapon;
        }

        public void UpdatePushWalls(double pushSpeed = 0.02)
        {
            if (!pushActive)
                return;

            pushProgress += pushSpeed;

            if (pushProgress >= 1.0)
            {
                // Move the wall one full step on the grid
                int wallId = map[pushX, pushY];
                map[pushX, pushY] = 0;

                pushX += pushDirX;
                pushY += pushDirY;
                map[pushX, pushY] = wallId;

                pushStepsLeft--;
                pushProgress = 0.0;

                // Check whether it should continue one more square or stop
                int nextX = pushX + pushDirX;
                int nextY = pushY + pushDirY;
                bool nextFree = nextX >= 0 && nextX < map.GetLength(0)
                             && nextY >= 0 && nextY < map.GetLength(1)
                             && map[nextX, nextY] == 0;

                if (pushStepsLeft <= 0 || !nextFree)
                {
                    pushActive = false;
                }
            }
        }

        public void UpdateDoors(double doorSpeed = 0.03)
        {
            int width = map.GetLength(0);
            int height = map.GetLength(1);

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    int id = map[x, y];
                    if (id < 90 || id > 101)
                        continue;

                    if (doorOpening[x, y])
                    {
                        // Open the door up to 1.0
                        if (doorOpen[x, y] < 1.0)
                        {
                            doorOpen[x, y] = Math.Min(1.0, doorOpen[x, y] + doorSpeed);
                        }
                    }
                    else
                    {
                        // Only close it if the player isn't standing in the middle of the doorway!
                        bool playerInDoor = ((int)(playerX - PlayerRadius) == x || (int)(playerX + PlayerRadius) == x)
                                         && ((int)(playerY - PlayerRadius) == y || (int)(playerY + PlayerRadius) == y);

                        if (!playerInDoor && doorOpen[x, y] > 0.0)
                        {
                            doorOpen[x, y] = Math.Max(0.0, doorOpen[x, y] - doorSpeed);
                        }
                    }
                }
            }
        }

        public void FireWeapon()
        {
            // Wait until the current shooting animation is complete
            if (weaponAnimFrame != 0)
                return;

            bool isKnife = (CurrentWeapon == 1);

            if (!isKnife)
            {
                if (Ammo <= 0)
                {
                    CurrentWeapon = 1; // Automatically switch to a knife when you run out of ammo
                    return;
                }
                Ammo--;

                if (CurrentWeapon >= 3)
                    sndMachineGun?.Play(); // Sound 20 for mashinegun / gatling
                else
                    sndPistol?.Play();     // Sound 13 for gun
            }
            else
            {
                sndKnife.Play();
            }

            //Ammo--;
            weaponAnimFrame = 1; // Start the 5-step animation (1 -> 2 -> 3 -> 4 -> 0)
            weaponAnimTimer = (CurrentWeapon >= 3) ? 2 : 3; // Number of frames per animation step

            double maxRange = isKnife ? 1.5 : double.MaxValue; // Kniven når bara 1.5 rutor!

            // Hitscan: find the nearest living enemy straight ahead in the line of sight
            double dirX = Math.Cos(playerAngle);
            double dirY = Math.Sin(playerAngle);

            SpriteInstance bestTarget = null;
            double bestDist = double.MaxValue;

            for (int i = 0; i < sprites.Count; i++)
            {
                SpriteInstance sp = sprites[i];

                // Only living enemies (ObjectId >= 108)
                if (sp.ObjectId < 108)
                    continue;

                double toEnemyX = sp.X - playerX;
                double toEnemyY = sp.Y - playerY;

                // How far in front of the player the guard is standing
                double forwardDist = toEnemyX * dirX + toEnemyY * dirY;
                if (forwardDist <= 0.2)
                    continue; // Behind the player

                // How far to the side of the line of sight the guard is standing
                double sideDist = Math.Abs(toEnemyX * dirY - toEnemyY * dirX);

                // Impact surface (0.35 squares wide)
                if (sideDist < 0.35 && forwardDist < bestDist && forwardDist <= maxRange)
                {
                    // Check that no wall is in the way (compare with the z-buffer in the center of the screen)
                    if (forwardDist < zBuffer[ScreenWidth / 2])
                    {
                        bestDist = forwardDist;
                        bestTarget = sp;
                    }
                }
            }

            if (bestTarget != null)
            {
                // Drop an ammunition magazine (+4 rounds) at the guard’s location (unless it was a dog)
                if (bestTarget.BaseSpriteIndex != 98) // 98 = hund (hundar har ingen ammo)
                {
                    sprites.Add(new SpriteInstance
                    {
                        X = bestTarget.X,
                        Y = bestTarget.Y,
                        SpriteIndex = 25, // Image for ammunition box/magazine (49 - 23 = 26)
                        ObjectId = 99    // Unique ID for dropped guard magazine (+4 amo)
                    });
                }

                // Drop the guard! Replace its sprite with the dead guard (index 1 in VSWAP.WL1)
                // and set ObjectId = 24 so it counts as a dead body on the floor
                int[] deathFrames = GetDeathFrames(bestTarget.BaseSpriteIndex);
                bestTarget.ObjectId = 24;
                bestTarget.IsAlert = false;
                bestTarget.ShootAnimTimer = 0;
                bestTarget.SpriteIndex = Math.Min(deathFrames[0], spriteTextures.Length - 1);
                bestTarget.DeathAnimTimer = deathFrames.Length * 5; // 25 frames for a soldier, 20 for a dog
                Score += 100;
                LastPickupMessage = "Träff! (+100 poäng)";

                pendingEnemyDieType = bestTarget.BaseSpriteIndex; // <-- Store which enemy died (49, 95, or 137)
                // Wait about 8 frames (~130 ms) so that the gunshot can be heard clearly first!
                pendingEnemyDieTimer = 20;
                //sndEnemyDie.Play();
            }
        }

        public void UpdateWeapon()
        {
            // Play a delayed death sound once the gunshot has finished playing
            if (pendingEnemyDieTimer > 0)
            {
                pendingEnemyDieTimer--;
                if (pendingEnemyDieTimer == 0)
                {
                    if (pendingEnemyDieType == 98)
                        sndDogDie?.Play();    // Soud 43 ("jiahh" / hundgnäll)
                    else if (pendingEnemyDieType == 137)
                        sndSsDie?.Play();     // Sound 17 ("Arrg")
                    else
                        sndEnemyDie?.Play();  // Sound 1 ("ahh")
                }
            }

            if (weaponAnimFrame == 0)
                return;

            weaponAnimTimer--;
            if (weaponAnimTimer <= 0)
            {
                weaponAnimFrame++;
                if (weaponAnimFrame > 4)
                {
                    weaponAnimFrame = 0; // Back to rest position (e.g., image 368)
                }
                else
                {
                    weaponAnimTimer = (CurrentWeapon >= 3) ? 2 : 3;
                }
            }
        }

        public void SelectWeapon(int weaponId)
        {
            if (weaponId == 1)
                CurrentWeapon = 1; // Knife (always carry one)
            else if (weaponId == 2)
                CurrentWeapon = 2; // Pistol (always carried)
            else if (weaponId == 3 && HasMachineGun)
                CurrentWeapon = 3; // Mashine Gun (if picked)
            else if (weaponId == 4 && HasChaingun)
                CurrentWeapon = 4; // Gatling Gun (if picked)
        }

        /*
        private void CreateWeaponSprites()
        {
            // 0 = Pistol, 1 = Pistol eld, 2 = Kulspruta, 3 = Kulspruta eld
            weaponSprites = new byte[4][];
            for (int i = 0; i < 4; i++)
                weaponSprites[i] = new byte[TextureSize * TextureSize * 4];

            // Rita Pistol (index 0 = vila, 1 = eld)
            DrawPixelRect(weaponSprites[0], 29, 34, 6, 18, 90, 90, 95);    // Pipa
            DrawPixelRect(weaponSprites[0], 30, 34, 2, 18, 150, 150, 160); // Ljusreflex på pipa
            DrawPixelRect(weaponSprites[0], 27, 48, 10, 16, 195, 145, 110); // Hand
            DrawPixelRect(weaponSprites[0], 28, 52, 8, 12, 70, 50, 35);    // Kolv

            // Kopiera pistol till eldbild och lägg till mynningsflamma
            Array.Copy(weaponSprites[0], weaponSprites[1], weaponSprites[0].Length);
            DrawPixelRect(weaponSprites[1], 24, 22, 16, 12, 255, 160, 20);  // Yttre flamma (orange)
            DrawPixelRect(weaponSprites[1], 28, 25, 8, 8, 255, 245, 120);   // Inre flamma (gulvit)

            // Rita Kulspruta (index 2 = vila, 3 = eld)
            DrawPixelRect(weaponSprites[2], 27, 30, 10, 22, 65, 68, 72);    // Bred pipa/låda
            DrawPixelRect(weaponSprites[2], 30, 26, 4, 6, 110, 115, 120);   // Mynning
            DrawPixelRect(weaponSprites[2], 24, 48, 16, 16, 195, 145, 110); // Båda händerna

            // Kopiera kulspruta till eldbild + kraftig flamma
            Array.Copy(weaponSprites[2], weaponSprites[3], weaponSprites[2].Length);
            DrawPixelRect(weaponSprites[3], 21, 14, 22, 14, 255, 140, 10);
            DrawPixelRect(weaponSprites[3], 26, 18, 12, 9, 255, 250, 160);
        }
        */

        /*
        private void DrawPixelRect(byte[] tex, int startX, int startY, int w, int h, byte r, byte g, byte b)
        {
            for (int y = startY; y < startY + h && y < TextureSize; y++)
            {
                for (int x = startX; x < startX + w && x < TextureSize; x++)
                {
                    int idx = (y * TextureSize + x) * 4;
                    tex[idx] = b;
                    tex[idx + 1] = g;
                    tex[idx + 2] = r;
                    tex[idx + 3] = 255;
                }
            }
        }
        */

        private void DrawWeapon()
        {
            if (Health <= 0 || spriteTextures == null)
                return;

            // Startindex i VSWAP.WL1:
            // 1 = Knife (368..372)
            // 2 = Pistol (373..377)
            // 3 = Mashine Gun (378..382)
            // 4 = Gatling Gun (383..387)
            int baseSprite = 368;
            if (CurrentWeapon == 2) baseSprite = 373;
            else if (CurrentWeapon == 3) baseSprite = 378;
            else if (CurrentWeapon == 4) baseSprite = 383;

            int texIdx = baseSprite + weaponAnimFrame; // +0 = rest (368), +1..+4 = hugg/fire (369..372)

            // Safety check in case the index is outside spriteTextures
            if (texIdx >= spriteTextures.Length)
                return;

            byte[] tex = spriteTextures[texIdx];

            // Scale up the 64x64 weapon so that it reaches a classic size at the bottom of the screen
            int weaponSize = (int)(ScreenHeight * 0.58);
            int startX = (ScreenWidth - weaponSize) / 2;
            int startY = ScreenHeight - weaponSize;
            int stride = ScreenWidth * 4;

            for (int y = 0; y < weaponSize; y++)
            {
                int screenY = startY + y;
                if (screenY < 0 || screenY >= ScreenHeight)
                    continue;

                int texY = (y * TextureSize) / weaponSize;

                for (int x = 0; x < weaponSize; x++)
                {
                    int screenX = startX + x;
                    if (screenX < 0 || screenX >= ScreenWidth)
                        continue;

                    int texX = (x * TextureSize) / weaponSize;
                    int srcIdx = (texY * TextureSize + texX) * 4;

                    // Skip transparent pixels around the weapon
                    if (tex[srcIdx + 3] == 0)
                        continue;

                    int dstIdx = screenY * stride + screenX * 4;
                    pixels[dstIdx] = tex[srcIdx];
                    pixels[dstIdx + 1] = tex[srcIdx + 1];
                    pixels[dstIdx + 2] = tex[srcIdx + 2];
                    pixels[dstIdx + 3] = 255;
                }
            }
        }

        private bool CanEnemyMoveTo(double targetX, double targetY)
        {
            const double radius = 0.25;

            // Check the walls and doors around the guard
            if (!IsTileEmpty((int)(targetX - radius), (int)(targetY - radius)) ||
                !IsTileEmpty((int)(targetX + radius), (int)(targetY - radius)) ||
                !IsTileEmpty((int)(targetX - radius), (int)(targetY + radius)) ||
                !IsTileEmpty((int)(targetX + radius), (int)(targetY + radius)))
            {
                return false;
            }

            // Stay at an appropriate distance in front of the player (do not walk straight into the camera)
            double dx = playerX - targetX;
            double dy = playerY - targetY;
            if (dx * dx + dy * dy < 0.85 * 0.85)
                return false;

            return true;
        }


        //For saving and restoring game data
        public class GameSaveState
        {
            public int CurrentLevel;
            public int Lives;
            public int SavedScore;

            public double PlayerX;
            public double PlayerY;
            public double PlayerAngle;

            public int Health;
            public int Ammo;
            public int Score;
            public int CurrentWeapon;
            public bool HasMachineGun;
            public bool HasChaingun;
            public bool HasGoldKey;
            public bool HasSilverKey;

            public int[,] MapCopy;
            public double[,] DoorOpenCopy;
            public bool[,] DoorOpeningCopy;
            public bool[,] PushWallCopy;

            public List<SavedSprite> SpritesCopy;

            public void SaveToFile(string filePath)
            {
                using (var fs = new FileStream(filePath, FileMode.Create, FileAccess.Write))
                using (var bw = new BinaryWriter(fs))
                {
                    bw.Write("WOLF3DSAVE"); // Header to verify that the file is valid
                    bw.Write(CurrentLevel);
                    bw.Write(Lives);
                    bw.Write(SavedScore);

                    bw.Write(PlayerX);
                    bw.Write(PlayerY);
                    bw.Write(PlayerAngle);

                    bw.Write(Health);
                    bw.Write(Ammo);
                    bw.Write(Score);
                    bw.Write(CurrentWeapon);
                    bw.Write(HasMachineGun);
                    bw.Write(HasChaingun);
                    bw.Write(HasGoldKey);
                    bw.Write(HasSilverKey);

                    int w = MapCopy.GetLength(0);
                    int h = MapCopy.GetLength(1);
                    bw.Write(w);
                    bw.Write(h);

                    for (int x = 0; x < w; x++)
                    {
                        for (int y = 0; y < h; y++)
                        {
                            bw.Write(MapCopy[x, y]);
                            bw.Write(DoorOpenCopy[x, y]);
                            bw.Write(DoorOpeningCopy[x, y]);
                            bw.Write(PushWallCopy[x, y]);
                        }
                    }

                    bw.Write(SpritesCopy.Count);
                    for (int i = 0; i < SpritesCopy.Count; i++)
                    {
                        SavedSprite sp = SpritesCopy[i];
                        bw.Write(sp.X);
                        bw.Write(sp.Y);
                        bw.Write(sp.SpriteIndex);
                        bw.Write(sp.BaseSpriteIndex);
                        bw.Write(sp.ObjectId);
                        bw.Write(sp.IsAlert);
                        bw.Write(sp.AttackCooldown);
                    }
                }
            }

            public static GameSaveState LoadFromFile(string filePath)
            {
                if (!File.Exists(filePath))
                    return null;

                using (var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read))
                using (var br = new BinaryReader(fs))
                {
                    if (br.ReadString() != "WOLF3DSAVE")
                        return null;

                    var state = new GameSaveState
                    {
                        CurrentLevel = br.ReadInt32(),
                        Lives = br.ReadInt32(),
                        SavedScore = br.ReadInt32(),

                        PlayerX = br.ReadDouble(),
                        PlayerY = br.ReadDouble(),
                        PlayerAngle = br.ReadDouble(),

                        Health = br.ReadInt32(),
                        Ammo = br.ReadInt32(),
                        Score = br.ReadInt32(),
                        CurrentWeapon = br.ReadInt32(),
                        HasMachineGun = br.ReadBoolean(),
                        HasChaingun = br.ReadBoolean(),
                        HasGoldKey = br.ReadBoolean(),
                        HasSilverKey = br.ReadBoolean()
                    };

                    int w = br.ReadInt32();
                    int h = br.ReadInt32();
                    state.MapCopy = new int[w, h];
                    state.DoorOpenCopy = new double[w, h];
                    state.DoorOpeningCopy = new bool[w, h];
                    state.PushWallCopy = new bool[w, h];

                    for (int x = 0; x < w; x++)
                    {
                        for (int y = 0; y < h; y++)
                        {
                            state.MapCopy[x, y] = br.ReadInt32();
                            state.DoorOpenCopy[x, y] = br.ReadDouble();
                            state.DoorOpeningCopy[x, y] = br.ReadBoolean();
                            state.PushWallCopy[x, y] = br.ReadBoolean();
                        }
                    }

                    int spriteCount = br.ReadInt32();
                    state.SpritesCopy = new List<SavedSprite>(spriteCount);
                    for (int i = 0; i < spriteCount; i++)
                    {
                        state.SpritesCopy.Add(new SavedSprite
                        {
                            X = br.ReadDouble(),
                            Y = br.ReadDouble(),
                            SpriteIndex = br.ReadInt32(),
                            BaseSpriteIndex = br.ReadInt32(),
                            ObjectId = br.ReadInt32(),
                            IsAlert = br.ReadBoolean(),
                            AttackCooldown = br.ReadInt32()
                        });
                    }

                    return state;
                }
            }
        }

        public class SavedSprite
        {
            public double X;
            public double Y;
            public int SpriteIndex;
            public int BaseSpriteIndex;
            public int ObjectId;
            public bool IsAlert;
            public int AttackCooldown;
        }

        public GameSaveState CreateSaveState()
        {
            var state = new GameSaveState
            {
                PlayerX = playerX,
                PlayerY = playerY,
                PlayerAngle = playerAngle,
                Health = Health,
                Ammo = Ammo,
                Score = Score,
                CurrentWeapon = CurrentWeapon,
                HasMachineGun = HasMachineGun,
                HasChaingun = HasChaingun,
                HasGoldKey = HasGoldKey,
                HasSilverKey = HasSilverKey,
                MapCopy = (int[,])map.Clone(),
                DoorOpenCopy = (double[,])doorOpen.Clone(),
                DoorOpeningCopy = (bool[,])doorOpening.Clone(),
                PushWallCopy = (bool[,])isPushWall.Clone(),
                SpritesCopy = new List<SavedSprite>(sprites.Count)
            };

            for (int i = 0; i < sprites.Count; i++)
            {
                SpriteInstance sp = sprites[i];
                state.SpritesCopy.Add(new SavedSprite
                {
                    X = sp.X,
                    Y = sp.Y,
                    SpriteIndex = sp.SpriteIndex,
                    BaseSpriteIndex = sp.BaseSpriteIndex,
                    ObjectId = sp.ObjectId,
                    IsAlert = sp.IsAlert,
                    AttackCooldown = sp.AttackCooldown
                });
            }

            sndSwitch.Play();
            return state;
        }

        public void RestoreSaveState(GameSaveState state)
        {
            if (state == null)
                return;

            playerX = state.PlayerX;
            playerY = state.PlayerY;
            playerAngle = state.PlayerAngle;
            Health = state.Health;
            Ammo = state.Ammo;
            Score = state.Score;
            CurrentWeapon = state.CurrentWeapon;
            HasMachineGun = state.HasMachineGun;
            HasChaingun = state.HasChaingun;
            HasGoldKey = state.HasGoldKey;
            HasSilverKey = state.HasSilverKey;

            map = (int[,])state.MapCopy.Clone();
            doorOpen = (double[,])state.DoorOpenCopy.Clone();
            doorOpening = (bool[,])state.DoorOpeningCopy.Clone();
            isPushWall = (bool[,])state.PushWallCopy.Clone();

            pushActive = false;
            damageFlashTimer = 0;
            weaponAnimFrame = 0;

            sprites.Clear();
            for (int i = 0; i < state.SpritesCopy.Count; i++)
            {
                SavedSprite saved = state.SpritesCopy[i];
                sprites.Add(new SpriteInstance
                {
                    X = saved.X,
                    Y = saved.Y,
                    SpriteIndex = saved.SpriteIndex,
                    BaseSpriteIndex = saved.BaseSpriteIndex,
                    ObjectId = saved.ObjectId,
                    IsAlert = saved.IsAlert,
                    AttackCooldown = saved.AttackCooldown
                });
            }

            sndSwitch.Play();
        }
        /*
        private void DrawWeapon()
        {
            if (weaponSprites == null)
                return;

            int baseIdx = (CurrentWeapon >= 2) ? 2 : 0;
            int firingOffset = (weaponAnimFrame == 2) ? 1 : 0;
            byte[] tex = weaponSprites[baseIdx + firingOffset];

            // Skala upp 64x64-vapnet så det får klassisk storlek längst ner på skärmen
            int weaponSize = (int)(ScreenHeight * 0.55); // ca 330x330 pixlar
            int startX = (ScreenWidth - weaponSize) / 2;
            int startY = ScreenHeight - weaponSize;
            int stride = ScreenWidth * 4;

            for (int y = 0; y < weaponSize; y++)
            {
                int screenY = startY + y;
                if (screenY < 0 || screenY >= ScreenHeight)
                    continue;

                int texY = (y * TextureSize) / weaponSize;

                for (int x = 0; x < weaponSize; x++)
                {
                    int screenX = startX + x;
                    if (screenX < 0 || screenX >= ScreenWidth)
                        continue;

                    int texX = (x * TextureSize) / weaponSize;
                    int srcIdx = (texY * TextureSize + texX) * 4;

                    // Hoppa över genomskinliga pixlar runt vapnet
                    if (tex[srcIdx + 3] == 0)
                        continue;

                    int dstIdx = screenY * stride + screenX * 4;
                    pixels[dstIdx] = tex[srcIdx];
                    pixels[dstIdx + 1] = tex[srcIdx + 1];
                    pixels[dstIdx + 2] = tex[srcIdx + 2];
                    pixels[dstIdx + 3] = 255;
                }
            }
        }
        */
    }

}