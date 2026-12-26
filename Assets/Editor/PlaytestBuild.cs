using System.IO;
using System.IO.Compression;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

// Tools > Wire and Warfare > Build Windows Client (to share)
//
// One click from the editor to a zip you can send to players:
//   Builds/Wire_and_Warfare_WW1-v0.2.0-Client/      the game + HOW TO PLAY.txt
//   Builds/Wire_and_Warfare_WW1-v0.2.0-Client.zip   what you share
//
// Tools > Wire and Warfare > Build Windows Playtest is the same game plus the
// host's tools (StartServer/StartBots scripts, below), for you and anyone
// running a server. Both builds of one version can play together.
//
// Always builds Test Area, whatever the Build Profiles scene list says, and
// leaves Unity's do-not-ship debug folders out of the zip. Builds/ is
// already in .gitignore.
//
// Tools > Wire and Warfare > Bump Patch Version raises 0.2.0 to 0.2.1. Do it
// before each build you hand out: the join check only lets in players whose
// version matches the host's exactly.
//
// Every build folder also gets StartServer.bat, which runs the game as a
// dedicated server with no window (see DedicatedServerBoot).
// Tools > Wire and Warfare > Build Windows Dedicated Server makes a smaller,
// server-only build, but needs Unity's "Windows Dedicated Server Build
// Support" module.
public static class PlaytestBuild
{
    private const string ScenePath = "Assets/Test Area.unity";
    private const string BuildsFolder = "Builds";
    private const string ServerScriptName = "StartServer.bat";
    private const string StopScriptName = "StopServer.bat";
    private const string ReadmeName = "HOW TO PLAY.txt";

    [MenuItem("Tools/Wire and Warfare/Build Windows Client (to share)", priority = 0)]
    public static void BuildWindowsClient()
    {
        BuildWindows(false, true);
    }

    [MenuItem("Tools/Wire and Warfare/Build Windows Playtest", priority = 0)]
    public static void BuildWindowsPlaytest()
    {
        BuildWindows(false);
    }

    [MenuItem("Tools/Wire and Warfare/Build Windows Dedicated Server", priority = 2)]
    public static void BuildWindowsDedicatedServer()
    {
        if (!HasDedicatedServerModule())
        {
            EditorUtility.DisplayDialog("Dedicated server build",
                "The Windows Dedicated Server Build Support module is not installed for this Unity version.\n\n" +
                "Add it in Unity Hub: Installs > " + Application.unityVersion + " > Manage > Add modules.\n\n" +
                "Until then, the normal playtest build can already run as a server: use " + ServerScriptName +
                " in its folder.", "OK");
            return;
        }

        BuildWindows(true);
    }

    // For scripts and CI, with no dialogs and no version bump:
    //   Unity.exe -batchmode -quit -projectPath <project>
    //     -executeMethod PlaytestBuild.BuildFromCommandLine -buildOutput <folder>
    // Builds the normal Windows player (plus StartServer/StartBots scripts)
    // into <folder> and exits with code 1 if the build fails. Add
    // -development for a Development build (needed for the bots' -lag/-loss),
    // -clientBuild for the player build (HOW TO PLAY.txt instead of the scripts;
    // not -client, which Unity itself claims)
    // and -zipBuild to also write <folder>.zip.
    public static void BuildFromCommandLine()
    {
        string[] args = System.Environment.GetCommandLineArgs();
        string outputFolder = null;
        bool development = System.Array.Exists(args, arg => arg == "-development");
        bool client = System.Array.Exists(args, arg => arg == "-clientBuild");
        bool zip = System.Array.Exists(args, arg => arg == "-zipBuild");

        for (int i = 0; i < args.Length - 1; i++)
        {
            if (args[i] == "-buildOutput")
            {
                outputFolder = Path.GetFullPath(args[i + 1]);
            }
        }

        if (string.IsNullOrEmpty(outputFolder))
        {
            Debug.LogError("[Build] Missing -buildOutput <folder>.");
            EditorApplication.Exit(1);
            return;
        }

        Directory.CreateDirectory(outputFolder);
        string exeName = PlayerSettings.productName + ".exe";

        BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = Path.Combine(outputFolder, exeName),
            target = BuildTarget.StandaloneWindows64,
            targetGroup = BuildTargetGroup.Standalone,
            subtarget = (int)StandaloneBuildSubtarget.Player,
            options = development ? BuildOptions.Development : BuildOptions.None
        });

        if (report.summary.result != BuildResult.Succeeded)
        {
            Debug.LogError("[Build] " + report.summary.result + " with " + report.summary.totalErrors + " error(s).");
            EditorApplication.Exit(1);
            return;
        }

        if (client)
        {
            WriteClientReadme(outputFolder, exeName, PlayerSettings.bundleVersion);
        }
        else
        {
            WriteServerScript(outputFolder, exeName);
        }

        if (zip)
        {
            string rootName = Path.GetFileName(outputFolder.TrimEnd('\\', '/'));
            TakeOutPrivateNames(outputFolder);
            ZipBuild(outputFolder, outputFolder.TrimEnd('\\', '/') + ".zip", rootName);
        }

        Debug.Log("[Build] " + PlayerSettings.bundleVersion + (development ? " (Development)" : "") + (client ? " client" : "") +
            " built to " + outputFolder + (zip ? " (zipped)" : "") + ".");
    }

    private static void BuildWindows(bool dedicatedServer, bool client = false)
    {
        string title = client ? "Client build" : dedicatedServer ? "Dedicated server build" : "Playtest build";

        if (!File.Exists(ScenePath))
        {
            EditorUtility.DisplayDialog(title, "Could not find " + ScenePath + ".", "OK");
            return;
        }

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;
        }

        string version = PlayerSettings.bundleVersion;
        string folderName = BuildVersion.BuildFolderName(PlayerSettings.productName, version)
            + (client ? "-Client" : dedicatedServer ? "-Server" : "");
        string projectRoot = Directory.GetParent(Application.dataPath).FullName;
        string buildsRoot = Path.Combine(projectRoot, BuildsFolder);
        string outputFolder = Path.Combine(buildsRoot, folderName);
        string zipPath = outputFolder + ".zip";
        string exePath = Path.Combine(outputFolder, PlayerSettings.productName + ".exe");

        if (Directory.Exists(outputFolder) || File.Exists(zipPath))
        {
            int choice = EditorUtility.DisplayDialogComplex(title,
                "A build for version " + version + " already exists.\n\n" +
                "If friends already have it, bump the version first. Otherwise players on the old and new build " +
                "will be let into the same game.",
                "Bump version and build", "Cancel", "Overwrite " + version);

            if (choice == 1)
            {
                return;
            }

            if (choice == 0)
            {
                BumpPatchVersion();
                BuildWindows(dedicatedServer, client);
                return;
            }

            DeleteIfPresent(outputFolder, zipPath);
        }

        Directory.CreateDirectory(outputFolder);

        BuildPlayerOptions options = new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = exePath,
            target = BuildTarget.StandaloneWindows64,
            targetGroup = BuildTargetGroup.Standalone,
            subtarget = (int)(dedicatedServer ? StandaloneBuildSubtarget.Server : StandaloneBuildSubtarget.Player),
            options = BuildOptions.None
        };

        BuildReport report = BuildPipeline.BuildPlayer(options);

        if (report.summary.result != BuildResult.Succeeded)
        {
            EditorUtility.DisplayDialog(title,
                "The build " + report.summary.result.ToString().ToLower() + ". See the Console for errors.", "OK");
            return;
        }

        if (client)
        {
            WriteClientReadme(outputFolder, PlayerSettings.productName + ".exe", version);
        }
        else
        {
            WriteServerScript(outputFolder, PlayerSettings.productName + ".exe");
        }

        try
        {
            EditorUtility.DisplayProgressBar(title, "Zipping " + folderName + "...", 0.9f);
            TakeOutPrivateNames(outputFolder);
            ZipBuild(outputFolder, zipPath, folderName);
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }

        long megabytes = new FileInfo(zipPath).Length / (1024 * 1024);
        Debug.Log(title + " " + version + " ready: " + zipPath + " (" + megabytes + " MB).");
        EditorUtility.RevealInFinder(zipPath);
    }

    [MenuItem("Tools/Wire and Warfare/Bump Patch Version", priority = 1)]
    public static void BumpPatchVersion()
    {
        string previous = PlayerSettings.bundleVersion;
        string next = BuildVersion.BumpPatch(previous);

        PlayerSettings.bundleVersion = next;
        AssetDatabase.SaveAssets();

        Debug.Log("Version " + previous + " -> " + next + ". Commit ProjectSettings/ProjectSettings.asset with the build.");
    }

    // What a player needs to know, next to the exe in the client zip. Keep
    // the controls in step with GameSettings' default binds.
    private static void WriteClientReadme(string folder, string exeName, string version)
    {
        string[] lines =
        {
            PlayerSettings.productName + " - version " + version,
            "",
            "PLAYING",
            "1. Unzip the whole folder somewhere, like the Desktop. Do not run the game from inside the zip.",
            "2. Run \"" + exeName + "\".",
            "   If Windows says \"Windows protected your PC\", click More info > Run anyway (the game is not signed yet).",
            "3. Type your name and the host's address (like 81.2.3.4 or 81.2.3.4:7770),",
            "   plus the password if the host set one, then click Join.",
            "4. If Windows Firewall asks, click Allow.",
            "Alone? Click Test range to try every class, elite and gun by yourself.",
            "",
            "\"Version mismatch\" means your copy is not the host's version: ask the host for the latest zip.",
            "",
            "CONTROLS (change them in Esc > Options)",
            "  W A S D        move",
            "  Space          jump, hop over sandbags (on a ladder: let go)",
            "                 ladder: walk into it and hold W to climb, S to come down",
            "  Left Ctrl      crouch",
            "  Left Shift     sprint",
            "  Left mouse     fire (double-barrelled shotguns: hold it for both barrels, one kick for the two)",
            "  Right mouse    aim down sights / look through binoculars or, over the top, the Scout's trench periscope",
            "                 flamethrower: hold it for a second and let go: a shot that downs a man, a quarter of the tank",
            "                 bandages in hand: hold it to bandage a teammate (1 s), left mouse is you (4 s);",
            "                 10 health a second for 10 s",
            "                 ammo pouch in hand: give a teammate a clip, left mouse is you",
            "                 grenade satchel in hand (Engineer): give a teammate two grenades",
            "                 morphine in hand: hold it for a teammate (1 s), left mouse is you (2 s);",
            "                 30 s faster and harder to kill",
            "                 whistle in hand (Officer): left mouse, everybody near runs faster for 30 s",
            "                 trench mortar in hand (Support): left mouse sets it down, then A D turn it, W S tip the tube,",
            "                 Shift = quickly; right mouse is the map: read off TURN and metres, find TUBE in the table;",
            "                 left mouse fires (five bombs, then 8 s), F leaves it or mans it again. A mate who can see tells you where they fall;",
            "                 the wind carries them off and changes: look at the flags over the objectives",
            "  Spotting       looking through binoculars or the periscope, left mouse marks the spot for your side and its mortars;",
            "                 at the mortar a click on it on the map lays it there and fires. Bombs on a mark land twice as close, on one marked by two right on it",
            "                 it is slow to turn alone: a mate beside it presses F to help, then it loads and turns faster",
            "                 shovel, pickaxe or sword in hand: fill earth back in, left mouse digs and hits",
            "  Mouse wheel    zoom the binoculars and the periscope",
            "  R              reload",
            "                 an empty gun is reloaded by itself",
            "  1 2 3 4 5      switch item",
            "  F              build / use; at a Medic with bandages: be bandaged; at a Support with a pouch: a clip;",
            "                 at an Engineer with a satchel: two grenades, once a minute;",
            "                 hold it at a wooden box (your spawn trench, the west bridge): your class's elite kit, yours till you die",
            "  V              melee with your shovel, whatever you hold; while sprinting with a bayonet: bayonet charge",
            "  B              Engineer: build menu. Officer: fire support, then left mouse marks the target",
            "                 explosions only hurt what they can see of you: crouch in a hole or behind sandbags",
            "                 close to a finished trench wall, what bursts behind it does half the damage",
            "                 a roof: F on the wall or sandbags on one side, then F on the other side",
            "  X              looking at a blueprint: remove it, its supplies come back",
            "  Q              gas mask on / off: yellow-green gas (an Officer's shells, a Medic's grenade) kills in seconds without it; you cannot aim with it on",
            "  G              take down a built structure",
            "  Hold E         revive a downed teammate",
            "  Tab            scoreboard",
            "  T or Enter     chat to everyone",
            "  Y              team chat",
            "  Esc            pause menu and options",
            "",
            "FOUND A BUG?",
            "Press F8 right when it happens: it saves a screenshot and marks the moment in the log.",
            "Then Esc > OPEN LOG FOLDER and send the host Player.log and the bug-*.png files.",
            "",
            "HOSTING",
            "Anyone can click Host instead of Join. Friends outside your house need UDP port 7770",
            "forwarded on your router to your PC; the Host panel shows the address to give them."
        };

        File.WriteAllText(Path.Combine(folder, ReadmeName), string.Join("\r\n", lines) + "\r\n");
    }

    // Runs the build headless as a dedicated server. The settings are on
    // the command line so they are easy to change in a text editor.
    private static void WriteServerScript(string folder, string exeName)
    {
        string[] lines =
        {
            "@echo off",
            "rem Runs a dedicated server: no window and no player of its own.",
            "rem Players join this PC's address like any host. Stop it with StopServer.bat:",
            "rem the server has no window, so closing this one does not stop it.",
            "rem -port        UDP port players connect to (forward it on the router)",
            "rem -maxplayers  most players at once",
            "rem -minplayers  players needed before warmup ends and round 1 starts",
            "rem Add -mode conquest or -mode attack for another game mode (default: the scene's mode, Front Line).",
            "rem Add -password yourword to the line below to keep strangers out (not encrypted: use a throwaway word).",
            "rem The log is written to server.log next to this file.",
            "echo Server running. Stop it with StopServer.bat. Log: \"%~dp0server.log\"",
            "\"%~dp0" + exeName + "\" -batchmode -nographics -server -port 7770 -maxplayers 32 -minplayers 2 -logFile \"%~dp0server.log\"",
            "echo Server stopped.",
            "pause"
        };

        File.WriteAllText(Path.Combine(folder, ServerScriptName), string.Join("\r\n", lines) + "\r\n");

        // Stops only the server process (by the id it wrote on start), so a
        // copy of the game you are playing on the same PC keeps running.
        string[] stopLines =
        {
            "@echo off",
            "if not exist \"%~dp0" + DedicatedServerBoot.PidFileName + "\" (",
            "  echo No server is running from this folder.",
            "  pause",
            "  exit /b",
            ")",
            "set /p SERVERPID=<\"%~dp0" + DedicatedServerBoot.PidFileName + "\"",
            // The file outlives a crash or reboot, and Windows reuses process
            // ids: only kill the id if it is still this game.
            "taskkill /PID %SERVERPID% /FI \"IMAGENAME eq " + exeName + "\" /F",
            "del \"%~dp0" + DedicatedServerBoot.PidFileName + "\"",
            "pause"
        };

        File.WriteAllText(Path.Combine(folder, StopScriptName), string.Join("\r\n", stopLines) + "\r\n");

        // Bot players for load testing (BotClient). Each bot is a whole copy
        // of the game, so a normal PC manages a handful, not thirty.
        string[] botLines =
        {
            "@echo off",
            "rem Starts bot players for load testing. They join like real players and run around shooting.",
            "rem Usage: StartBots.bat [how many] [address] [password]",
            "rem   StartBots.bat 6                    6 bots joining this PC",
            "rem   StartBots.bat 6 81.2.3.4 trench42  6 bots joining another host that has a password",
            "rem Each bot is a full copy of the game (several hundred MB of memory). Stop them with StopBots.bat.",
            "setlocal",
            "set COUNT=%~1",
            "if \"%COUNT%\"==\"\" set COUNT=4",
            "set ADDRESS=%~2",
            "if \"%ADDRESS%\"==\"\" set ADDRESS=127.0.0.1",
            "set PASSWORDARG=",
            "if not \"%~3\"==\"\" set PASSWORDARG=-password %~3",
            "for /L %%i in (1,1,%COUNT%) do (",
            "  start \"\" \"%~dp0" + exeName + "\" -batchmode -nographics -bot -connect %ADDRESS% -name Bot%%i %PASSWORDARG% -logFile \"%~dp0bot%%i.log\"",
            ")",
            "echo Started %COUNT% bots joining %ADDRESS%. Logs: bot1.log, bot2.log... Stop them with StopBots.bat.",
            "pause"
        };

        File.WriteAllText(Path.Combine(folder, "StartBots.bat"), string.Join("\r\n", botLines) + "\r\n");

        string[] stopBotLines =
        {
            "@echo off",
            "setlocal enabledelayedexpansion",
            "set FOUND=0",
            "for %%f in (\"%~dp0bot-*.pid\") do (",
            "  set /p BOTPID=<\"%%f\"",
            "  taskkill /PID !BOTPID! /FI \"IMAGENAME eq " + exeName + "\" /F",
            "  del \"%%f\"",
            "  set FOUND=1",
            ")",
            "if \"%FOUND%\"==\"0\" echo No bots are running from this folder.",
            "pause"
        };

        File.WriteAllText(Path.Combine(folder, "StopBots.bat"), string.Join("\r\n", stopBotLines) + "\r\n");
    }

    private static bool HasDedicatedServerModule()
    {
        try
        {
            string engine = BuildPipeline.GetPlaybackEngineDirectory(BuildTarget.StandaloneWindows64, BuildOptions.None);
            string variations = Path.Combine(engine, "Variations");

            return Directory.Exists(variations) && Directory.GetDirectories(variations, "*server*").Length > 0;
        }
        catch (System.Exception)
        {
            return false;
        }
    }

    // Unity writes debug-symbol folders next to the build that must not be
    // shipped (and roughly double the download). Everything else goes in,
    // under one top-level folder so unzipping does not spray files.
    // Whoever made the build stays out of it: compiled code remembers his Windows folder, and the
    // settings his Unity organisation, which is usually made from an email address. Letter for
    // letter, so that nothing else in the files moves.
    private static void TakeOutPrivateNames(string folder)
    {
        var latin = System.Text.Encoding.GetEncoding(28591);
        var names = new System.Collections.Generic.List<string> { System.Environment.UserName };
        var organization = System.Text.RegularExpressions.Regex.Match(File.ReadAllText("ProjectSettings/ProjectSettings.asset"), @"organizationId: *(\S+)");
        if (organization.Success) names.Add(organization.Groups[1].Value);

        foreach (string file in Directory.GetFiles(folder, "*", SearchOption.AllDirectories))
        {
            bool code = file.EndsWith(".dll") && file.Contains("Managed");
            if (!code && Path.GetFileName(file) != "globalgamemanagers") continue;

            string before = latin.GetString(File.ReadAllBytes(file)), after = before;
            foreach (string name in names)
            {
                // The user's name only as a folder: by itself it may be any word.
                string old = name == names[0] ? "\\Users\\" + name + "\\" : name;
                string blank = name == names[0] ? "\\Users\\" + new string('x', name.Length) + "\\" : new string('x', name.Length);
                after = after.Replace(old, blank).Replace(Wide(old), Wide(blank));
            }

            if (!ReferenceEquals(after, before) && after != before) File.WriteAllBytes(file, latin.GetBytes(after));
        }
    }

    // As it stands in a file with two bytes a letter.
    private static string Wide(string text) => string.Join("\0", text.ToCharArray()) + "\0";

    private static void ZipBuild(string sourceFolder, string zipPath, string rootName)
    {
        using (FileStream zipStream = new FileStream(zipPath, FileMode.Create))
        using (ZipArchive archive = new ZipArchive(zipStream, ZipArchiveMode.Create))
        {
            foreach (string file in Directory.GetFiles(sourceFolder, "*", SearchOption.AllDirectories))
            {
                string relative = file.Substring(sourceFolder.Length).TrimStart('\\', '/');

                if (IsDoNotShip(relative))
                {
                    continue;
                }

                string entryName = rootName + "/" + relative.Replace('\\', '/');
                ZipArchiveEntry entry = archive.CreateEntry(entryName, System.IO.Compression.CompressionLevel.Optimal);

                using (Stream entryStream = entry.Open())
                using (FileStream fileStream = File.OpenRead(file))
                {
                    fileStream.CopyTo(entryStream);
                }
            }
        }
    }

    private static bool IsDoNotShip(string relativePath)
    {
        string firstFolder = relativePath.Split('\\', '/')[0];

        return firstFolder.EndsWith("_DoNotShip") || firstFolder.EndsWith("_ButDontShipItWithYourGame");
    }

    private static void DeleteIfPresent(string folder, string zipPath)
    {
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, true);
        }

        if (File.Exists(zipPath))
        {
            File.Delete(zipPath);
        }
    }
}

// A build with physics switched off looks fine until somebody falls: no
// ragdolls, helmets or trigger zones. An editor script that steps physics by
// hand can leave the project like that.
public class PhysicsOnInBuilds : UnityEditor.Build.IPreprocessBuildWithReport
{
    public int callbackOrder => 0;

    public void OnPreprocessBuild(BuildReport report)
    {
        if (Physics.simulationMode != SimulationMode.FixedUpdate)
        {
            Debug.LogWarning("[Build] Physics was set to " + Physics.simulationMode + ": put back to Fixed Update (Project Settings > Physics > Simulation Mode).");
            Physics.simulationMode = SimulationMode.FixedUpdate;
        }
    }
}
