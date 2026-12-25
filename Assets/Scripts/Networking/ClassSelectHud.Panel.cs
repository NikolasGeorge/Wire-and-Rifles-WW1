using System.Collections.Generic;
using UnityEngine;

// The look of the deploy screen: a dark board along the bottom with a card for each
// class (ClassIcons) and what he carries under it, each with its key and a picture of
// the real model (Resources/KitPictures, made by Tools > Wire and Warfare > Set Up Kit
// Pictures; none = only the name). Colours are those of the Officer's fire support.
public partial class ClassSelectHud
{
    private static readonly Color Board = new Color(0.06f, 0.05f, 0.04f, 0.9f), Edge = new Color(0.55f, 0.48f, 0.36f, 0.9f),
        Card = new Color(0.16f, 0.15f, 0.12f, 1f), CardOver = new Color(0.28f, 0.25f, 0.19f, 1f), CardEdge = new Color(0.45f, 0.4f, 0.3f, 0.8f),
        Paper = new Color(0.8f, 0.74f, 0.6f, 1f), Ink = new Color(0.13f, 0.1f, 0.07f), Cream = new Color(0.93f, 0.88f, 0.76f), Gold = new Color(1f, 0.78f, 0.3f);

    private const float PanelHeight = 262f;
    private static float PanelTop => GuiScale.Height - PanelHeight;

    // ---- Pieces ----

    private enum Face { Plain, Stencil, Typed }

    private static readonly Dictionary<(int, TextAnchor, Color, Face), GUIStyle> styles = new Dictionary<(int, TextAnchor, Color, Face), GUIStyle>();

    private static GUIStyle Text(int size, TextAnchor anchor, Color colour, Face face = Face.Plain)
    {
        if (styles.TryGetValue((size, anchor, colour, face), out GUIStyle style))
        {
            return style;
        }

        style = new GUIStyle(GUI.skin.label) { fontSize = size, alignment = anchor, fontStyle = FontStyle.Bold, wordWrap = false, padding = new RectOffset() };
        style.normal.textColor = style.hover.textColor = colour;
        if (face == Face.Stencil) GuiFonts.Heading(style);
        if (face == Face.Typed) GuiFonts.Typed(style);
        return styles[(size, anchor, colour, face)] = style;
    }

    private static bool Over(Rect rect) => GUI.enabled && rect.Contains(Event.current.mousePosition);

    // A flat box that can be clicked; what is on it is drawn by whoever asks.
    private static bool Clicked(Rect rect) => GUI.Button(rect, GUIContent.none, GUIStyle.none);

    private static void Box(Rect rect, Color fill, Color edge, float thick = 1f)
    {
        GuiScale.RoundedBox(rect, fill, 5f);
        GuiScale.RoundedBox(rect, edge, 5f, thick);
    }

    private static void Tinted(Rect rect, Texture picture, Color colour)
    {
        if (picture != null)
        {
            GUI.DrawTexture(rect, picture, ScaleMode.ScaleToFit, true, 0f, colour, 0f, 0f);
        }
    }

    private static readonly Dictionary<string, Texture2D> pictures = new Dictionary<string, Texture2D>();

    private static Texture2D Picture(string id)
    {
        if (!pictures.TryGetValue(id, out Texture2D picture))
        {
            pictures[id] = picture = Resources.Load<Texture2D>("KitPictures/" + id);
        }

        return picture;
    }

    private static string WeaponPicture(WeaponId weapon) => "Weapon." + weapon;

    // Either side has its own rifles.
    private WeaponId[] Weapons => PlayerClasses.Options(selectedClass, selectedTeam);

    private string EquipmentPicture(EquipmentType equipment) => WeaponVisuals.EquipmentItemId(equipment, selectedTeam, selectedClass);

    // ---- The board ----

    private void DrawBottomPanel()
    {
        var board = new Rect(0f, PanelTop, GuiScale.Width, PanelHeight);
        GUI.DrawTexture(board, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, Board, 0f, 0f);
        GUI.DrawTexture(new Rect(0f, PanelTop, GuiScale.Width, 2f), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, Edge, 0f, 0f);
        DrawClassStrip(PanelTop + 14f);
        GUI.Label(new Rect(0f, PanelTop + 112f, GuiScale.Width, 24f), PlayerClasses.Get(selectedClass).description, Text(17, TextAnchor.MiddleCenter, Cream, Face.Typed));
        DrawLoadoutStrip();
    }

    private void DrawClassStrip(float y)
    {
        const float wide = 160f, high = 92f, gap = 8f;
        float x = (GuiScale.Width - ClassOrder.Length * (wide + gap) + gap) * 0.5f;

        for (int i = 0; i < ClassOrder.Length; i++)
        {
            PlayerClass playerClass = ClassOrder[i];
            bool picked = playerClass == selectedClass;
            var card = new Rect(x + i * (wide + gap), y, wide, high);
            Box(card, picked ? Paper : Over(card) ? CardOver : Card, picked ? Gold : CardEdge, picked ? 2f : 1f);
            Color colour = picked ? Ink : Cream;
            Tinted(new Rect(card.center.x - 26f, card.y + 9f, 52f, 52f), ClassIcons.Get(playerClass), colour);
            GUI.Label(new Rect(card.x, card.y + 64f, wide, 24f), PlayerClasses.Get(playerClass).displayName.ToUpper(), Text(18, TextAnchor.MiddleCenter, colour, Face.Stencil));

            if (Clicked(card))
            {
                SelectClass(playerClass);
            }
        }
    }

    // The tiles from left to right: dropdown ids.
    private static readonly int[] TileOrder = { 1, 2, 5, 3, 4 };
    private const float WeaponWide = 300f, TileWide = 168f, TileHigh = 108f, TileGap = 8f;

    // Where a tile is; also where its list of choices opens from.
    private void GetDropdownRect(int id, out Rect rect)
    {
        const int others = 4;
        float x = (GuiScale.Width - WeaponWide - others * (TileWide + TileGap)) * 0.5f;
        int place = System.Array.IndexOf(TileOrder, id);
        rect = place == 0 ? new Rect(x, PanelTop + 142f, WeaponWide, TileHigh)
            : new Rect(x + WeaponWide + TileGap + (place - 1) * (TileWide + TileGap), PanelTop + 142f, TileWide, TileHigh);
    }

    private void DrawLoadoutStrip()
    {
        PlayerClassDefinition definition = PlayerClasses.Get(selectedClass);
        WeaponId[] weapons = Weapons;

        if (weapons == null || weapons.Length == 0)
        {
            return;
        }

        loadout.weaponIndex = Mathf.Clamp(loadout.weaponIndex, 0, weapons.Length - 1);
        WeaponId weapon = weapons[loadout.weaponIndex];
        DrawTile(1, "1", WeaponProfiles.Get(weapon).displayName, WeaponPicture(weapon), weapons.Length > 1);
        DrawTile(2, "2", LoadoutData.GetGrenadeName(loadout.grenade), WeaponVisuals.GrenadeItemId(loadout.grenade), definition.customizableLoadout);

        // The digging tool is a choice only for the Engineer, the equipment for every class that
        // has more than two to pick from.
        DrawTile(5, "3", LoadoutData.GetDigToolName(loadout.digTool), WeaponVisuals.ToolItemId(loadout.digTool, selectedTeam), LoadoutData.GetDigToolPool(selectedClass).Length > 1);
        DrawTile(3, "4", LoadoutData.GetEquipmentName(loadout.equipment1), EquipmentPicture(loadout.equipment1), EquipmentPool().Length > 2);
        DrawTile(4, "5", LoadoutData.GetEquipmentName(loadout.equipment2), EquipmentPicture(loadout.equipment2), EquipmentPool().Length > 2);
    }

    // Its picture on paper, the name under it. One that can be changed says so.
    private void DrawTile(int id, string key, string name, string picture, bool choice)
    {
        GetDropdownRect(id, out Rect tile);

        // The open one stays clickable (to close it); nothing else is while a list is open.
        bool open = openDropdown == id;
        GUI.enabled = openDropdown == 0 || open;
        bool over = choice && Over(tile);
        Box(tile, over || open ? CardOver : Card, open || over ? Gold : CardEdge, open ? 2f : 1f);
        var paper = new Rect(tile.x + 4f, tile.y + 4f, tile.width - 8f, tile.height - 34f);
        GuiScale.RoundedBox(paper, choice ? Paper : new Color(0.62f, 0.57f, 0.46f, 1f), 3f);
        Tinted(new Rect(paper.x + 6f, paper.y + 4f, paper.width - 12f, paper.height - 8f), Picture(picture), Color.white);
        GUI.Label(new Rect(tile.x + 4f, tile.yMax - 30f, tile.width - 8f, 28f), name.ToUpper(), Text(name.Length > 17 && id != 1 ? 12 : 14, TextAnchor.MiddleCenter, Cream));

        var badge = new Rect(tile.x + 8f, tile.y + 8f, 20f, 20f);
        GuiScale.RoundedBox(badge, new Color(0.13f, 0.1f, 0.07f, 0.85f), 4f);
        GUI.Label(badge, key, Text(13, TextAnchor.MiddleCenter, Cream));

        if (choice)
        {
            var pill = new Rect(tile.xMax - 68f, tile.y + 8f, 60f, 18f);
            GuiScale.RoundedBox(pill, over || open ? Gold : new Color(0.13f, 0.1f, 0.07f, 0.85f), 4f);
            GUI.Label(pill, open ? "CLOSE" : "CHANGE", Text(11, TextAnchor.MiddleCenter, over || open ? Ink : Gold));

            if (Clicked(tile))
            {
                openDropdown = open ? 0 : id;
            }
        }

        GUI.enabled = openDropdown == 0;
    }

    // The choices of the open tile, drawn last so that they lie on top; upwards from it.
    private void DrawOpenDropdownList()
    {
        if (openDropdown == 0)
        {
            return;
        }

        GetDropdownRect(openDropdown, out Rect tile);
        List<(string name, string picture)> options = GetDropdownOptions(openDropdown);
        const float rowHigh = 58f, pad = 6f;
        float wide = Mathf.Max(tile.width, 330f);
        float high = options.Count * rowHigh + pad * 2f;
        var list = new Rect(Mathf.Min(tile.x, GuiScale.Width - wide - 10f), tile.y - high - 8f, wide, high);
        Box(list, new Color(Board.r, Board.g, Board.b, 0.97f), Edge, 2f);

        for (int i = 0; i < options.Count; i++)
        {
            var row = new Rect(list.x + pad, list.y + pad + i * rowHigh + 2f, wide - pad * 2f, rowHigh - 4f);
            bool chosen = i == ChosenOption(openDropdown);
            Box(row, Over(row) ? CardOver : Card, chosen ? Gold : CardEdge, chosen ? 2f : 1f);
            var paper = new Rect(row.x + 4f, row.y + 4f, 116f, row.height - 8f);
            GuiScale.RoundedBox(paper, Paper, 3f);
            Tinted(new Rect(paper.x + 4f, paper.y + 2f, paper.width - 8f, paper.height - 4f), Picture(options[i].picture), Color.white);
            GUI.Label(new Rect(paper.xMax + 12f, row.y, row.xMax - paper.xMax - 16f, row.height), options[i].name.ToUpper(), Text(15, TextAnchor.MiddleLeft, chosen ? Gold : Cream));

            if (Clicked(row))
            {
                ApplyDropdownChoice(openDropdown, i);
                openDropdown = 0;
                return;
            }
        }

        // Anywhere else puts it away.
        if (Event.current.type == EventType.MouseDown && !list.Contains(Event.current.mousePosition) && !tile.Contains(Event.current.mousePosition))
        {
            openDropdown = 0;
            Event.current.Use();
        }
    }

    // What a list has to offer: names and pictures.
    private List<(string name, string picture)> GetDropdownOptions(int id)
    {
        var options = new List<(string, string)>();

        switch (id)
        {
            case 1:
                foreach (WeaponId weapon in Weapons) options.Add((WeaponProfiles.Get(weapon).displayName, WeaponPicture(weapon)));
                break;
            case 2:
                foreach (GrenadeType grenade in LoadoutData.AssaultGrenadePool) options.Add((LoadoutData.GetGrenadeName(grenade), WeaponVisuals.GrenadeItemId(grenade)));
                break;
            case 3:
            case 4:
                foreach (EquipmentType equipment in EquipmentChoices(id)) options.Add((LoadoutData.GetEquipmentName(equipment), EquipmentPicture(equipment)));
                break;
            case 5:
                foreach (DigTool tool in LoadoutData.GetDigToolPool(selectedClass)) options.Add((LoadoutData.GetDigToolName(tool), WeaponVisuals.ToolItemId(tool, selectedTeam)));
                break;
        }

        return options;
    }

    private int ChosenOption(int id)
    {
        switch (id)
        {
            case 1: return loadout.weaponIndex;
            case 2: return System.Array.IndexOf(LoadoutData.AssaultGrenadePool, loadout.grenade);
            case 3: return EquipmentChoices(id).IndexOf(loadout.equipment1);
            case 4: return EquipmentChoices(id).IndexOf(loadout.equipment2);
            default: return System.Array.IndexOf(LoadoutData.GetDigToolPool(selectedClass), loadout.digTool);
        }
    }

    // ---- Buttons ----

    private void DrawDeployButton()
    {
        var rect = new Rect(GuiScale.Width - 270f, PanelTop - 82f, 240f, 64f);
        RoundPhase phase = TeamTicketManager.Phase;
        bool preRound = phase == RoundPhase.PreRound;
        bool roundDecided = TeamTicketManager.IsMatchOver || RoundRules.IsRoundDecided(phase);
        bool ready = preRound && deployWhenRoundStarts;
        string label = "DEPLOY";

        if (roundDecided)
        {
            label = "ROUND OVER";
        }
        else if (ready)
        {
            int seconds = TeamTicketManager.Instance != null ? TeamTicketManager.Instance.PhaseSecondsRemaining : 0;
            label = "READY  (" + seconds + ")";
        }

        bool previousEnabled = GUI.enabled;
        GUI.enabled = previousEnabled && !roundDecided;
        Color fill = roundDecided ? Card : ready ? new Color(0.36f, 0.55f, 0.28f) : new Color(0.86f, 0.62f, 0.2f);
        if (Over(rect)) fill = Color.Lerp(fill, Color.white, 0.22f);
        Box(rect, fill, roundDecided ? CardEdge : Cream, 2f);
        GUI.Label(rect, label, Text(28, TextAnchor.MiddleCenter, roundDecided ? Cream : ready ? Color.white : Ink, Face.Stencil));

        if (Clicked(rect))
        {
            if (preRound)
            {
                // Toggle: a second click un-readies.
                LoadoutData.Set(selectedClass, loadout);
                deployWhenRoundStarts = !deployWhenRoundStarts;
            }
            else
            {
                SendDeploy();
            }
        }

        GUI.enabled = previousEnabled;

        if (preRound && !ready && !roundDecided)
        {
            GUI.Label(new Rect(rect.x, rect.y - 24f, rect.width, 20f), "PRESS TO READY UP", Text(14, TextAnchor.MiddleCenter, Cream, Face.Typed));
        }
    }

    private void DrawChangeTeamButton()
    {
        var rect = new Rect(30f, PanelTop - 58f, 170f, 40f);
        Box(rect, Over(rect) ? CardOver : new Color(Card.r, Card.g, Card.b, 0.92f), CardEdge);
        GUI.Label(rect, "CHANGE TEAM", Text(17, TextAnchor.MiddleCenter, Cream, Face.Stencil));

        if (Clicked(rect))
        {
            teamConfirmed = false;
            pickedDugout = -1;
            selectedTeam = Team.Neutral;
            selectedSpawnIndex = ClosestSpawn;
            deployWhenRoundStarts = false;
        }
    }

    private void DrawTopBar()
    {
        GUI.DrawTexture(new Rect(0f, 0f, GuiScale.Width, 46f), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, Board, 0f, 0f);
        GUI.DrawTexture(new Rect(0f, 44f, GuiScale.Width, 2f), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, Edge, 0f, 0f);
        Tinted(new Rect(16f, 4f, 48f, 36f), Picture("Helmet." + (selectedTeam == Team.CentralPowers ? "Central" : "Allied")), Color.white);
        GUI.Label(new Rect(74f, 0f, 500f, 44f), selectedTeam == Team.AlliedPowers ? "ALLIED POWERS" : "CENTRAL POWERS", Text(20, TextAnchor.MiddleLeft, Cream, Face.Stencil));
        GUI.Label(new Rect(GuiScale.Width - 710f, 0f, 500f, 46f), "CLICK A MARKER ON THE MAP TO PICK YOUR SPAWN", Text(14, TextAnchor.MiddleRight, Cream, Face.Typed));
    }

    // ---- Which side ----

    private void DrawTeamScreen()
    {
        GUI.DrawTexture(new Rect(0f, 0f, GuiScale.Width, GuiScale.Height), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, new Color(0.04f, 0.035f, 0.03f, 0.72f), 0f, 0f);
        GUI.Label(new Rect(0f, GuiScale.Height * 0.22f, GuiScale.Width, 60f), "WIRE AND WARFARE", Text(52, TextAnchor.MiddleCenter, Cream, Face.Stencil));
        GUI.Label(new Rect(0f, GuiScale.Height * 0.22f + 62f, GuiScale.Width, 28f), "CHOOSE YOUR SIDE", Text(20, TextAnchor.MiddleCenter, Paper, Face.Typed));

        GetTeamSizes(out int allied, out int central);
        int maxImbalance = ClassSpawnManager.Instance != null ? ClassSpawnManager.Instance.maxTeamImbalance : -1;
        bool alliedOpen = TeamBalanceRules.CanJoin(allied, central, maxImbalance);
        bool centralOpen = TeamBalanceRules.CanJoin(central, allied, maxImbalance);

        // A zero-gap setting can close both; then let the server place them.
        if (!alliedOpen && !centralOpen)
        {
            alliedOpen = true;
            centralOpen = true;
        }

        const float wide = 360f, high = 260f, gap = 40f;
        float x = GuiScale.Width * 0.5f, y = GuiScale.Height * 0.38f;
        DrawTeamCard(new Rect(x - gap * 0.5f - wide, y, wide, high), "ALLIED POWERS", Team.AlliedPowers, allied, alliedOpen);
        DrawTeamCard(new Rect(x + gap * 0.5f, y, wide, high), "CENTRAL POWERS", Team.CentralPowers, central, centralOpen);
    }

    private void DrawTeamCard(Rect card, string name, Team team, int players, bool open)
    {
        bool previousEnabled = GUI.enabled;
        GUI.enabled = previousEnabled && open;
        bool over = Over(card);
        Box(card, over ? CardOver : Card, over ? Gold : CardEdge, over ? 3f : 2f);
        var paper = new Rect(card.x + 8f, card.y + 8f, card.width - 16f, 156f);
        GuiScale.RoundedBox(paper, open ? Paper : new Color(0.45f, 0.42f, 0.36f), 4f);
        Tinted(new Rect(paper.x + 10f, paper.y + 8f, paper.width - 20f, paper.height - 16f), Picture("Helmet." + (team == Team.CentralPowers ? "Central" : "Allied")), new Color(1f, 1f, 1f, open ? 1f : 0.5f));
        GUI.Label(new Rect(card.x, card.y + 172f, card.width, 38f), name, Text(30, TextAnchor.MiddleCenter, open ? Cream : Edge, Face.Stencil));
        string count = players == 1 ? "1 PLAYER" : players + " PLAYERS";
        string role = TeamTicketManager.Instance != null ? TeamTicketManager.Instance.RoleLabel(team).ToUpper() : "";
        GUI.Label(new Rect(card.x, card.y + 214f, card.width, 26f), (role.Length > 0 ? role + "  -  " : "") + (open ? count : "FULL (" + count + ")"),
            Text(16, TextAnchor.MiddleCenter, open ? Cream : Gold, Face.Typed));

        if (Clicked(card))
        {
            selectedTeam = team;
            teamConfirmed = true;
            selectedSpawnIndex = ClosestSpawn;
        }

        GUI.enabled = previousEnabled;
    }
}
