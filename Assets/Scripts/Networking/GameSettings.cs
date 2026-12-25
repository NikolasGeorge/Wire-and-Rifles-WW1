using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// Rebindable player actions. Utility keys (Escape, Tab, ghost rotation, the
// aim-tuning keys) stay hardcoded and are intentionally not listed here.
public enum GameAction
{
    MoveForward,
    MoveBackward,
    MoveLeft,
    MoveRight,
    Jump,
    Crouch,
    Sprint,
    Reload,
    Interact,
    Deconstruct,
    Slot1,
    Slot2,
    Slot3,
    Slot4,
    Slot5,
    Revive,
    GasMask,
    Charge
}

// Central, persistent client settings (Graphics / Audio / Keybinds /
// Gameplay). Static so every input reader and the pause menu share one
// source of truth; backed by PlayerPrefs so choices survive restarts.
//
// Input code reads keys through Held()/Pressed() instead of touching
// Keyboard.current directly, which is what makes rebinding work.
// Volume sliders in Options > Audio, under the master volume.
public enum SoundCategory
{
    Weapons,
    Effects,
    Interface,
}

public static class GameSettings
{
    // ---- Graphics ----
    public static int QualityLevel;
    public static bool Fullscreen;
    public static bool VSync;
    public static bool Grass = true;                     // the dead grass on the fields (GroundGrass)
    public static float FieldOfView = DefaultFieldOfView; // hip-fire vertical FOV; aiming zoom is per weapon

    public const float DefaultFieldOfView = 80f;
    public const float MinFieldOfView = 65f;
    public const float MaxFieldOfView = 100f;

    // ---- Audio ----
    public static float MasterVolume;
    public static bool Muted;
    public static float WeaponsVolume = 1f;   // gunfire, reloads, bolts, explosions
    public static float EffectsVolume = 1f;   // footsteps, melee, tools, suppression ring
    public static float InterfaceVolume = 1f; // hit/kill sounds, telegram keys

    // ---- Gameplay ----
    public static bool TapToBuild;   // tap Interact to latch build/repair, vs. hold
    public static bool ToggleAds;    // right-click toggles ADS, vs. hold
    public static bool ToggleSprint; // tap Sprint to latch, vs. hold
    public static float MouseSensitivity = 1f; // multiplier on the player's base look speed
    public static float AimSensitivity = 1f;   // extra multiplier while zoomed in (look already slows by the zoom)
    public static bool ShowPerformance = true;  // FPS and ping in the top-right corner
    public static bool Funny = true;            // "The Funny": eyes on the field glasses (LensEyes)

    public const float MinSensitivity = 0.2f;
    public const float MaxSensitivity = 3f;

    // ---- Player ----
    // Name shown to other players; typed on the connection panel.
    public static string PlayerName = "";

    // ---- Keybinds ----
    private static readonly Dictionary<GameAction, Key> binds = new Dictionary<GameAction, Key>();

    public static event Action OnChanged;

    private static bool loaded;

    private static readonly Dictionary<GameAction, Key> Defaults = new Dictionary<GameAction, Key>
    {
        { GameAction.MoveForward, Key.W },
        { GameAction.MoveBackward, Key.S },
        { GameAction.MoveLeft, Key.A },
        { GameAction.MoveRight, Key.D },
        { GameAction.Jump, Key.Space },
        { GameAction.Crouch, Key.LeftCtrl },
        { GameAction.Sprint, Key.LeftShift },
        { GameAction.Reload, Key.R },
        { GameAction.Interact, Key.F },
        { GameAction.Deconstruct, Key.G },
        { GameAction.Slot1, Key.Digit1 },
        { GameAction.Slot2, Key.Digit2 },
        { GameAction.Slot3, Key.Digit3 },
        { GameAction.Slot4, Key.Digit4 },
        { GameAction.Slot5, Key.Digit5 },
        { GameAction.Revive, Key.E },
        { GameAction.GasMask, Key.Q },
        { GameAction.Charge, Key.V }
    };

    // Apply saved settings at startup, before any scene input runs.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        Load();
        ApplyGraphics();
        ApplyAudio();
    }

    public static void Load()
    {
        if (loaded)
        {
            return;
        }

        loaded = true;

        QualityLevel = PlayerPrefs.GetInt("gfx_quality", QualitySettings.GetQualityLevel());
        Fullscreen = PlayerPrefs.GetInt("gfx_fullscreen", Screen.fullScreen ? 1 : 0) == 1;
        VSync = PlayerPrefs.GetInt("gfx_vsync", QualitySettings.vSyncCount > 0 ? 1 : 0) == 1;
        Grass = PlayerPrefs.GetInt("gfx_grass", 1) == 1;
        FieldOfView = Mathf.Clamp(PlayerPrefs.GetFloat("gfx_fov", DefaultFieldOfView), MinFieldOfView, MaxFieldOfView);

        MasterVolume = PlayerPrefs.GetFloat("aud_master", 1f);
        Muted = PlayerPrefs.GetInt("aud_muted", 0) == 1;
        WeaponsVolume = Mathf.Clamp01(PlayerPrefs.GetFloat("aud_weapons", 1f));
        EffectsVolume = Mathf.Clamp01(PlayerPrefs.GetFloat("aud_effects", 1f));
        InterfaceVolume = Mathf.Clamp01(PlayerPrefs.GetFloat("aud_interface", 1f));

        TapToBuild = PlayerPrefs.GetInt("gp_tapbuild", 0) == 1;
        ToggleAds = PlayerPrefs.GetInt("gp_toggleads", 0) == 1;
        ToggleSprint = PlayerPrefs.GetInt("gp_togglesprint", 0) == 1;
        MouseSensitivity = Mathf.Clamp(PlayerPrefs.GetFloat("gp_sensitivity", 1f), MinSensitivity, MaxSensitivity);
        AimSensitivity = Mathf.Clamp(PlayerPrefs.GetFloat("gp_aimsensitivity", 1f), MinSensitivity, MaxSensitivity);
        ShowPerformance = PlayerPrefs.GetInt("gp_showperf", 1) == 1;
        Funny = PlayerPrefs.GetInt("gp_funny", 1) == 1;
        PlayerName = PlayerNameRules.Sanitize(PlayerPrefs.GetString("net_player_name", ""));

        binds.Clear();

        foreach (KeyValuePair<GameAction, Key> pair in Defaults)
        {
            int stored = PlayerPrefs.GetInt("kb_" + pair.Key, (int)pair.Value);
            binds[pair.Key] = (Key)stored;
        }

        // An action newer than his settings, on a key he has given to something else: it has
        // none till he picks one, or that key would do both.
        foreach (GameAction action in Defaults.Keys)
        {
            if (!PlayerPrefs.HasKey("kb_" + action) && IsTaken(binds[action], action))
            {
                binds[action] = Key.None;
            }
        }
    }

    private static bool IsTaken(Key key, GameAction by)
    {
        foreach (KeyValuePair<GameAction, Key> pair in binds)
        {
            if (pair.Key != by && pair.Value == key && PlayerPrefs.HasKey("kb_" + pair.Key))
            {
                return true;
            }
        }

        return false;
    }

    // Saved on its own: the connection panel changes it without touching
    // (or re-applying) the rest of the settings.
    public static void SetPlayerName(string name)
    {
        Load();
        PlayerName = PlayerNameRules.Sanitize(name);
        PlayerPrefs.SetString("net_player_name", PlayerName);
        PlayerPrefs.Save();
    }

    public static void Save()
    {
        PlayerPrefs.SetInt("gfx_quality", QualityLevel);
        PlayerPrefs.SetInt("gfx_fullscreen", Fullscreen ? 1 : 0);
        PlayerPrefs.SetInt("gfx_vsync", VSync ? 1 : 0);
        PlayerPrefs.SetInt("gfx_grass", Grass ? 1 : 0);
        PlayerPrefs.SetFloat("gfx_fov", FieldOfView);

        PlayerPrefs.SetFloat("aud_master", MasterVolume);
        PlayerPrefs.SetInt("aud_muted", Muted ? 1 : 0);
        PlayerPrefs.SetFloat("aud_weapons", WeaponsVolume);
        PlayerPrefs.SetFloat("aud_effects", EffectsVolume);
        PlayerPrefs.SetFloat("aud_interface", InterfaceVolume);

        PlayerPrefs.SetInt("gp_tapbuild", TapToBuild ? 1 : 0);
        PlayerPrefs.SetInt("gp_toggleads", ToggleAds ? 1 : 0);
        PlayerPrefs.SetInt("gp_togglesprint", ToggleSprint ? 1 : 0);
        PlayerPrefs.SetFloat("gp_sensitivity", MouseSensitivity);
        PlayerPrefs.SetFloat("gp_aimsensitivity", AimSensitivity);
        PlayerPrefs.SetInt("gp_showperf", ShowPerformance ? 1 : 0);
        PlayerPrefs.SetInt("gp_funny", Funny ? 1 : 0);

        foreach (KeyValuePair<GameAction, Key> pair in binds)
        {
            PlayerPrefs.SetInt("kb_" + pair.Key, (int)pair.Value);
        }

        PlayerPrefs.Save();

        ApplyGraphics();
        ApplyAudio();

        OnChanged?.Invoke();
    }

    public static void ApplyGraphics()
    {
        // Only what is new: this runs every time the menu closes. A new quality
        // level is a hitch, and the window may have been changed by Alt+Enter.
        int level = Mathf.Clamp(QualityLevel, 0, QualitySettings.names.Length - 1);

        if (QualitySettings.GetQualityLevel() != level)
        {
            QualitySettings.SetQualityLevel(level, true);
        }

        QualitySettings.vSyncCount = VSync ? 1 : 0;

        if (appliedFullscreen != Fullscreen)
        {
            appliedFullscreen = Fullscreen;
            Screen.fullScreenMode = Fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
        }
    }

    private static bool? appliedFullscreen;

    public static void ApplyAudio()
    {
        AudioListener.volume = Muted ? 0f : Mathf.Clamp01(MasterVolume);
    }

    // Each sound scales its own volume by its category (read at play time,
    // or every frame for loops, so the sliders act live). Master and Mute
    // stay on the AudioListener.
    public static float Volume(SoundCategory category)
    {
        Load();

        switch (category)
        {
            case SoundCategory.Weapons: return WeaponsVolume;
            case SoundCategory.Effects: return EffectsVolume;
            case SoundCategory.Interface: return InterfaceVolume;
            default: return 1f;
        }
    }

    // ---- Keybinds ----

    public static Key GetKey(GameAction action)
    {
        Load();
        return binds.TryGetValue(action, out Key key) ? key : Key.None;
    }

    public static void SetKey(GameAction action, Key key)
    {
        Load();

        // One key, one thing: whatever had it gets the one this had.
        foreach (GameAction other in new List<GameAction>(binds.Keys))
        {
            if (other != action && binds[other] == key && key != Key.None)
            {
                binds[other] = GetKey(action);
            }
        }

        binds[action] = key;
    }

    public static void ResetKeybindsToDefault()
    {
        Load();

        foreach (KeyValuePair<GameAction, Key> pair in Defaults)
        {
            binds[pair.Key] = pair.Value;
        }
    }

    public static string DisplayName(GameAction action)
    {
        Key key = GetKey(action);
        return key == Key.None ? "—" : key.ToString();
    }

    // As it stands on the key: for the small badges of the HUD.
    public static string ShortName(GameAction action)
    {
        return DisplayName(action).Replace("Digit", "").Replace("Numpad", "Num ").Replace("Left", "L ").Replace("Right", "R ").ToUpperInvariant();
    }

    // ---- Input reads (rebind-aware) ----

    public static bool Held(GameAction action)
    {
        // Typing in chat must not walk, reload or build.
        if (Keyboard.current == null || ChatBox.BlocksInput)
        {
            return false;
        }

        Key key = GetKey(action);
        return key != Key.None && Keyboard.current[key].isPressed;
    }

    public static bool Pressed(GameAction action)
    {
        // Typing in chat must not walk, reload or build.
        if (Keyboard.current == null || ChatBox.BlocksInput)
        {
            return false;
        }

        Key key = GetKey(action);
        return key != Key.None && Keyboard.current[key].wasPressedThisFrame;
    }
}
