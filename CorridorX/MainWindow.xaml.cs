using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;

namespace CorridorX
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : Window
    {
        private Raycaster raycaster;

        private const double MoveSpeed = 0.08;
        private const double TurnSpeed = 0.02;

        //small face
        private int faceLookTimer = 0;
        private int faceLookDir = 0;
        private int lastRenderedFaceHealth = -1;
        private int lastRenderedFaceDir = -99;

        //Lives
        private int lives = 3;
        private int savedScore = 0;
        private int currentLevel = 0;
        private bool deathProcessed = false;

        //Save/Load
        private bool f5WasPressed = false;
        private bool f9WasPressed = false;
        private const string QuickSavePath = "quicksave.dat";

        static string dataFolder = System.IO.Path.Combine(
                AppDomain.CurrentDomain.BaseDirectory,
                "Wolf3DData");

        string vswapFile = System.IO.Path.Combine(dataFolder, "VSWAP.WL1");
        string mapHeadFile = System.IO.Path.Combine(dataFolder, "MAPHEAD.WL1");
        string mapTempFile = System.IO.Path.Combine(dataFolder, "MAPTEMP.WL1");

        public MainWindow()
        {
            InitializeComponent();

            raycaster = new Raycaster(mapHeadFile, mapTempFile, vswapFile, levelIndex: 0);

            GameImage.Source = raycaster.Bitmap;

            // Here, you "subscribe" to the WPF rendering loop – it starts automatically!
            CompositionTarget.Rendering += GameLoop;
        }

        private bool spaceWasPressed = false;
        private bool f2WasPressed = false;
        private bool f3WasPressed = false;
        private void GameLoop(object sender, EventArgs e)
        {
            bool f2Pressed = Keyboard.IsKeyDown(Key.F2);
            if(f2Pressed && !f2WasPressed)
            {
                raycaster.Health += 10;
                if(raycaster.Health > 100)
                {
                    raycaster.Health = 100;
                }
            }
            f2WasPressed = f2Pressed;

            bool f3Pressed = Keyboard.IsKeyDown(Key.F3);
            if (f3Pressed && !f3WasPressed)
            {
                raycaster.Ammo += 10;
                if(raycaster.Ammo>100)
                {
                    raycaster.Ammo = 100;
                }
            }
            f3WasPressed = f3Pressed;

            // Quick Load (F9) - works both when you are alive and when you have just died!
            bool f9Pressed = Keyboard.IsKeyDown(Key.F9);
            if (f9Pressed && !f9WasPressed &&  System.IO.File.Exists(QuickSavePath))
            {
                var loadedState = Raycaster.GameSaveState.LoadFromFile(QuickSavePath);
                if (loadedState != null)
                {
                    if (currentLevel != loadedState.CurrentLevel)
                    {
                        currentLevel = loadedState.CurrentLevel;
                        raycaster = new Raycaster(mapHeadFile, mapTempFile, vswapFile, currentLevel);
                        GameImage.Source = raycaster.Bitmap;
                    }

                    lives = loadedState.Lives;
                    savedScore = loadedState.SavedScore;
                    deathProcessed = false;

                    raycaster.RestoreSaveState(loadedState);
                    this.Title = "CorridorX - Spel laddat från fil (F9)!";
                    UpdateHud();
                    raycaster.Render();
                }
            }
            f9WasPressed = f9Pressed;

            // If the player is dead: lock the controls and wait for R
            if (raycaster.Health <= 0)
            {
                // Subtract one life ONCE, right when the player dies
                if (!deathProcessed)
                {
                    deathProcessed = true;
                    lives--;
                }

                if (Keyboard.IsKeyDown(Key.R))
                {
                    if (lives > 0)
                    {
                        // Keep the points from previous attempts and restart the level
                        savedScore += raycaster.Score;
                    }
                    else
                    {
                        // GAME OVER: start over completely from the beginning with 3 lives and 0 points
                        lives = 3;
                        savedScore = 0;
                        currentLevel = 0;
                    }

                    deathProcessed = false;
                    raycaster = new Raycaster(mapHeadFile, mapTempFile, vswapFile, currentLevel);
                    GameImage.Source = raycaster.Bitmap;
                }

                raycaster.UpdateEnemies();
                UpdateHud();
                raycaster.Render();
                return;
            }

            // Quick Save (F5) - only when the player is alive
            bool f5Pressed = Keyboard.IsKeyDown(Key.F5);
            if (f5Pressed && !f5WasPressed)
            {
                var state = raycaster.CreateSaveState();
                state.CurrentLevel = currentLevel;
                state.Lives = lives;
                state.SavedScore = savedScore;
                state.SaveToFile(QuickSavePath);

                this.Title = "CorridorX - Spel sparat (F5)!";
            }
            f5WasPressed = f5Pressed;

            if (Keyboard.IsKeyDown(Key.Up))
                raycaster.MoveForward(MoveSpeed);

            if (Keyboard.IsKeyDown(Key.Down))
                raycaster.MoveBackward(MoveSpeed);

            if (Keyboard.IsKeyDown(Key.Left))
                raycaster.TurnLeft(TurnSpeed);

            if (Keyboard.IsKeyDown(Key.Right))
                raycaster.TurnRight(TurnSpeed);


            // Open/close door once per press of Space or E
            bool spacePressed = Keyboard.IsKeyDown(Key.Space) || Keyboard.IsKeyDown(Key.E);
            if (spacePressed && !spaceWasPressed)
            {
                raycaster.Interact();
            }
            spaceWasPressed = spacePressed;

            // Move doors that are in the process of opening/closing
            raycaster.UpdateDoors();
            raycaster.UpdatePushWalls();
            raycaster.UpdatePickups();

            // Swap weapons with 1, 2, 3, 4
            if (Keyboard.IsKeyDown(Key.D1) || Keyboard.IsKeyDown(Key.NumPad1)) raycaster.SelectWeapon(1);
            if (Keyboard.IsKeyDown(Key.D2) || Keyboard.IsKeyDown(Key.NumPad2)) raycaster.SelectWeapon(2);
            if (Keyboard.IsKeyDown(Key.D3) || Keyboard.IsKeyDown(Key.NumPad3)) raycaster.SelectWeapon(3);
            if (Keyboard.IsKeyDown(Key.D4) || Keyboard.IsKeyDown(Key.NumPad4)) raycaster.SelectWeapon(4);

            // Shoot using Ctrl (LeftCtrl or RightCtrl)
            if (Keyboard.IsKeyDown(Key.LeftCtrl) || Keyboard.IsKeyDown(Key.RightCtrl))
            {
                raycaster.FireWeapon();
            }

            raycaster.UpdateWeapon();
            raycaster.UpdateEnemies();

            if (raycaster.LevelCompleted)
            {
                // Save the points from the completed level
                savedScore += raycaster.Score;
                /*
                 *When raycaster.IsSecretExit becomes true in Interact() 
                 *(e.g., in the secret elevator room on Floor 1 / E1M1, located behind 
                 *the chain of pushwalls in the top-left/northwest corner of the level), 
                 *you can send the player directly to Floor 10 
                 *(currentLevel = 9, the secret level E1M10/E1M9) in GameLoop:                 
                */
                if (raycaster.IsSecretExit)
                {
                    currentLevel = 9; // The Secret level (Floor 10)
                }
                else
                {
                    // If you were on the secret floor (9), you return to Floor 2 (index 1); otherwise, +1.
                    currentLevel = (currentLevel == 9) ? 1 : currentLevel + 1;
                    if (currentLevel > 8)
                        currentLevel = 0;
                }


                Raycaster nextLevel = new Raycaster(mapHeadFile, mapTempFile, vswapFile, currentLevel);
                nextLevel.CopyStatsFrom(raycaster); // Keep weapons, ammo, and health!

                raycaster = nextLevel;
                GameImage.Source = raycaster.Bitmap;
                UpdateHud();
                return;
            }

            if (raycaster.Health <= 0 && Keyboard.IsKeyDown(Key.R))
            {
                raycaster = new Raycaster(mapHeadFile, mapTempFile, vswapFile, levelIndex: 0);
                GameImage.Source = raycaster.Bitmap;
            }
            UpdateHud();
            //this.Title = $"CorridorX | HP: {raycaster.Health}% | Ammo: {raycaster.Ammo} | Poäng: {raycaster.Score} | {raycaster.LastPickupMessage}";
            raycaster.Render();
        }

        private void UpdateHud()
        {
            int newLives = raycaster.ConsumeExtraLives();
            if (newLives > 0)
            {
                lives = Math.Min(9, lives + newLives); // Max 9 lives, just like in the original
            }
            HudScore.Text = (savedScore + raycaster.Score).ToString();
            HudFloor.Text = (currentLevel + 1).ToString();
            HudLives.Text = Math.Max(0, lives).ToString();
            HudHealth.Text = raycaster.Health + "%";
            HudAmmo.Text = raycaster.Ammo.ToString();

            // Color health/ammo red if it starts becoming critical
            HudHealth.Foreground = raycaster.Health <= 25 ? Brushes.OrangeRed : Brushes.White;
            HudAmmo.Foreground = raycaster.Ammo <= 3 ? Brushes.OrangeRed : Brushes.White;

            // Keys (light up when you pick them up)
            HudGoldKey.Opacity = raycaster.HasGoldKey ? 1.0 : 0.15;
            HudSilverKey.Opacity = raycaster.HasSilverKey ? 1.0 : 0.15;

            // Aktuellt vapen
            if (raycaster.CurrentWeapon == 4) HudWeapon.Text = "GATLING";
            else if (raycaster.CurrentWeapon == 3) HudWeapon.Text = "MACHINE GUN";
            else if (raycaster.CurrentWeapon == 2) HudWeapon.Text = "PISTOL";
            else HudWeapon.Text = "KNIFE";

            // B.J. looks to the sides at regular intervals
            faceLookTimer++;
            if (faceLookTimer >= 45)
            {
                faceLookTimer = 0;
                faceLookDir = (faceLookDir == 0) ? ((DateTime.Now.Millisecond % 2 == 0) ? -1 : 1) : 0;
            }

            if (raycaster.Health != lastRenderedFaceHealth || faceLookDir != lastRenderedFaceDir)
            {
                lastRenderedFaceHealth = raycaster.Health;
                lastRenderedFaceDir = faceLookDir;
                HudFaceImage.Source = HudFaceGenerator.CreateFaceBitmap(raycaster.Health, faceLookDir);
            }
        }
    }
}
