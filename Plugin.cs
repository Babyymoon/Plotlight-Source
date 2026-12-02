using System.Numerics;
using System.Globalization;
using System.Reflection;
using System.Runtime.Versioning;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.Command;
using Dalamud.Interface.ImGuiNotification;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;

[assembly: AssemblyVersion("0.1.17.0")]
[assembly: TargetFramework(".NETCoreApp,Version=v10.0")]

namespace HousingBoard;

public sealed class Plugin : IDalamudPlugin
{
    private readonly IDalamudPluginInterface plugin;
    private readonly ICommandManager commands;
    private readonly IPlayerState player;
    private readonly IClientState client;
    private readonly INotificationManager notifications;
    private readonly Paissa api = new();
    private readonly Settings settings;
    private readonly Dictionary<uint, (World Data, DateTimeOffset Fetched)> cache = new();
    private Task<World[]>? worldListRequest;
    private Task<World>? plotRequest;
    private World[] worlds = Array.Empty<World>();
    private DateTimeOffset nextRefresh;
    private DateTimeOffset nextReminder;
    private string? worldError, plotError, travelError;
    private uint requestedWorld, chosenWorld, homeWorld;
    private string homeName = "";
    private ulong character;
    private Ticket? editingLotteryNumber;
    private Ticket? entryTravelTicket, entryRefreshTicket;
    private string? entryTravelError, entryRefreshError;
    private string lotteryNumberText = "";
    private int page, area, size, eligibility, sort;
    private bool open, dragging;
    private Vector2 dragOrigin;
    private Vector2 titleDragOrigin;
    private Vector2? nextWindowPosition;
    private (int District, int Ward, int Plot)? selected;
    private static readonly string[] Pages = { "Available Plots", "My Entries", "Settings" };

    public Plugin(IDalamudPluginInterface plugin, ICommandManager commands, IPlayerState player,
        IClientState client, INotificationManager notifications)
    {
        this.plugin = plugin;
        this.commands = commands;
        this.player = player;
        this.client = client;
        this.notifications = notifications;
        settings = plugin.GetPluginConfig() as Settings ?? new Settings();
        commands.AddHandler("/plotlight", new CommandInfo((_, _) => Open()) { HelpMessage = "Open Plotlight." });
        commands.AddHandler("/housingboard", new CommandInfo((_, _) => Open()) { ShowInHelp = false });
        plugin.UiBuilder.Draw += Draw;
        plugin.UiBuilder.OpenMainUi += Open;
        plugin.UiBuilder.OpenConfigUi += OpenSettings;
    }

    private void Save() => plugin.SavePluginConfig(settings);
    private void Open() => open = true;
    private void OpenSettings() { page = 2; Open(); }

    private void Draw()
    {
        if (!client.IsLoggedIn || !player.IsLoaded)
        {
            character = 0;
            return;
        }

        if (character != player.ContentId)
        {
            character = player.ContentId;
            editingLotteryNumber = null;
            homeWorld = player.HomeWorld.RowId;
            homeName = player.HomeWorld.ValueNullable?.Name.ToString() ?? "";
            SelectWorld(homeWorld);
            nextReminder = default;
        }

        var now = DateTimeOffset.UtcNow;
        if (now >= nextReminder)
        {
            nextReminder = now.AddSeconds(15);
            Remind(now);
        }

        if (worldListRequest is { IsCompleted: true } list)
        {
            if (list.IsCompletedSuccessfully)
                worlds = list.Result.OrderBy(world => world.Name, StringComparer.OrdinalIgnoreCase).ToArray();
            else
            {
                _ = list.Exception;
                worldError = "Could not load the world list.";
            }
            worldListRequest = null;
        }

        if (plotRequest is { IsCompleted: true } request)
        {
            if (request.IsCompletedSuccessfully && request.Result.Id == requestedWorld)
                {
                cache[requestedWorld] = (request.Result, now);
                if (entryRefreshTicket?.World == requestedWorld) entryRefreshError = null;
                if (requestedWorld == chosenWorld)
                {
                    plotError = null;
                    nextRefresh = now.AddMinutes(5);
                }
            }
            else
            {
                _ = request.Exception;
                if (requestedWorld == chosenWorld) plotError = "Could not load plots.";
                if (entryRefreshTicket?.World == requestedWorld)
                    entryRefreshError = "Could not refresh total entries.";
            }
            plotRequest = null;
        }

        if (!open)
        {
            if (settings.Launcher && !client.IsPvP && !client.IsGPosing) DrawLauncher(now);
            return;
        }

        if (page == 0)
        {
            if (worlds.Length == 0 && worldListRequest == null && worldError == null)
                worldListRequest = api.WorldsAsync();
            if (chosenWorld != 0 && plotRequest == null && now >= nextRefresh)
            {
                requestedWorld = chosenWorld;
                plotRequest = api.WorldAsync(requestedWorld);
                nextRefresh = now.AddMinutes(5);
            }
        }

        PushTheme();
        var workSize = ImGui.GetMainViewport().WorkSize;
        ImGui.SetNextWindowSize(Vector2.Min(new Vector2(1160, 820), workSize), ImGuiCond.FirstUseEver);
        ImGui.SetNextWindowSizeConstraints(new Vector2(860, 500), new Vector2(4096, 4096));
        if (nextWindowPosition is { } position)
        {
            ImGui.SetNextWindowPos(position, ImGuiCond.Always);
            nextWindowPosition = null;
        }
        if (ImGui.Begin("Plotlight###HousingBoard.Main.Retrowave",
            ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoMove))
        {
            var windowPosition = ImGui.GetWindowPos();
            DrawSidebar();
            ImGui.SameLine();
            ImGui.BeginChild("page", Vector2.Zero, false, ImGuiWindowFlags.AlwaysUseWindowPadding);
            if (settings.ActiveTheme == BoardTheme.Retrowave) DrawRetrowaveSurface(false);
            DrawPageTop(windowPosition);
            if (page == 0) DrawPlots(now);
            else if (page == 1) DrawTickets(now);
            else DrawSettings();
            ImGui.EndChild();
        }
        ImGui.End();
        ImGui.PopStyleColor(21);
        ImGui.PopStyleVar(6);
    }

    private void DrawPageTop(Vector2 windowPosition)
    {
        const float height = 34f;
        const float controlWidth = 34f;
        var origin = ImGui.GetCursorScreenPos();
        var width = ImGui.GetContentRegionAvail().X;
        var draw = ImGui.GetWindowDrawList();
        var textColor = ImGui.ColorConvertFloat4ToU32(Palette(0xf4eafc, 0x35204b));

        ImGui.InvisibleButton("Move Plotlight", new Vector2(width - 2 * controlWidth, height));
        if (ImGui.IsItemActivated()) titleDragOrigin = windowPosition;
        if (ImGui.IsItemActive() && ImGui.IsMouseDragging(ImGuiMouseButton.Left))
            nextWindowPosition = titleDragOrigin + ImGui.GetMouseDragDelta();

        const string title = "Plotlight";
        ImGui.SetWindowFontScale(1.2f);
        var titleSize = ImGui.CalcTextSize(title);
        draw.AddText(origin + new Vector2(4, (height - titleSize.Y) / 2), textColor, title);
        ImGui.SetWindowFontScale(1f);

        ImGui.SameLine(0, 0);
        ImGui.PushStyleColor(ImGuiCol.Button, Vector4.Zero);
        if (ImGui.Button("–##MinimizeHousingBoard", new Vector2(controlWidth, height)))
        {
            settings.Launcher = true;
            open = false;
            Save();
        }
        if (ImGui.IsItemHovered()) ImGui.SetTooltip("Minimize Plotlight");
        ImGui.SameLine(0, 0);
        if (ImGui.Button("×##CloseHousingBoard", new Vector2(controlWidth, height))) open = false;
        if (ImGui.IsItemHovered()) ImGui.SetTooltip("Close Plotlight");
        ImGui.PopStyleColor();

        ImGui.TextColored(Palette(0xf4eafc, 0x35204b), Pages[page]);
        ImGui.Separator();
    }
    private void SelectWorld(uint id)
    {
        chosenWorld = id;
        selected = null;
        travelError = null;
        area = 0;
        plotError = null;
        nextRefresh = cache.TryGetValue(id, out var saved) ? saved.Fetched.AddMinutes(5) : default;
    }

    private Vector4 Color(uint rgb) => new((rgb >> 16 & 255) / 255f, (rgb >> 8 & 255) / 255f, (rgb & 255) / 255f, 1);
    private Vector4 Palette(uint purple, uint light)
    {
        return settings.ActiveTheme switch
        {
            BoardTheme.Light => Color(Neutral(light, true)),
            BoardTheme.Dark => Color(Neutral(purple, false)),
            BoardTheme.Retrowave => Color(purple switch
            {
                0x201831 => 0x141423,
                0x2b2040 => 0x1e1b31,
                0x181226 => 0x10101c,
                0x271e39 => 0x201d33,
                0x312440 => 0x28213d,
                0x3c2a52 => 0x38305a,
                0x512b65 => 0x4c285f,
                0xffb0dd => 0xff99ca,
                _ => purple
            }),
            _ => Color(purple)
        };
    }

    private static uint Neutral(uint rgb, bool light)
    {
        if (light && rgb == 0xfff8fe) return 0xffffff;
        if (light && rgb == 0xf5eefb) return 0xffffff;
        if (!light && rgb == 0x201831) return 0x252525;
        if (!light && rgb == 0x181226) return 0x191919;
        if (!light && rgb == 0x2b2040) return 0x2d2d2d;
        if (rgb is 0x8cebd9 or 0x13695c or 0x9fe5ff or 0x225d85 or 0xc8f3a5 or 0x42661c
            or 0xffcb92 or 0x80450f or 0xffacd0 or 0x902954 or 0xc9bbff or 0x5d418d
            or 0xffb0dd or 0x8c3c45) return rgb;

        var gray = ((rgb >> 16 & 255) * 54 + (rgb >> 8 & 255) * 183 + (rgb & 255) * 19) >> 8;
        return gray * 0x010101;
    }

    private void DrawRetrowaveSurface(bool sidebar)
    {
        var top = ImGui.GetWindowPos();
        var size = ImGui.GetWindowSize();
        var middle = top + new Vector2(0, size.Y * .62f);
        var bottom = top + new Vector2(0, size.Y);
        var width = new Vector2(size.X, 0);
        var draw = ImGui.GetWindowDrawList();
        var blue = Ink(sidebar ? 0x182954u : 0x1b2c56u);
        var purple = Ink(sidebar ? 0x38204du : 0x39224du);
        var rose = Ink(sidebar ? 0x57273fu : 0x552939u);
        var peach = Ink(sidebar ? 0x67373cu : 0x684039u);

        draw.AddRectFilledMultiColor(top, middle + width, blue, purple, rose, purple);
        draw.AddRectFilledMultiColor(middle, bottom + width, purple, rose, peach, rose);
    }

    private static uint Ink(uint rgb) => 0xff000000 | ((rgb & 0xff) << 16)
        | (rgb & 0x00ff00) | ((rgb >> 16) & 0xff);

    private void PushTheme()
    {
        ImGui.PushStyleVar(ImGuiStyleVar.WindowRounding, 10f);
        ImGui.PushStyleVar(ImGuiStyleVar.ChildRounding, 14f);
        ImGui.PushStyleVar(ImGuiStyleVar.FrameRounding, 10f);
        ImGui.PushStyleVar(ImGuiStyleVar.FramePadding, new Vector2(8, 5));
        ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, new Vector2(8, 8));
        ImGui.PushStyleVar(ImGuiStyleVar.CellPadding, new Vector2(7, 7));
        ImGui.PushStyleColor(ImGuiCol.TitleBg, Palette(0x261834, 0xead8f6));
        ImGui.PushStyleColor(ImGuiCol.TitleBgActive, Palette(0x412352, 0xe7c6f4));
        ImGui.PushStyleColor(ImGuiCol.TableHeaderBg, Palette(0x3c2a52, 0xe9d5f4));
        ImGui.PushStyleColor(ImGuiCol.TableRowBg, settings.ActiveTheme == BoardTheme.Retrowave ? new Vector4(.09f, .08f, .16f, .68f) : Palette(0x271e39, 0xfaf1fc));
        ImGui.PushStyleColor(ImGuiCol.TableRowBgAlt, settings.ActiveTheme == BoardTheme.Retrowave ? new Vector4(.19f, .13f, .25f, .56f) : Palette(0x312440, 0xf1e3f7));
        ImGui.PushStyleColor(ImGuiCol.TableBorderLight, Palette(0x443353, 0xe7d5ee));
        ImGui.PushStyleColor(ImGuiCol.Separator, Palette(0x634779, 0xcaa7df));
        ImGui.PushStyleColor(ImGuiCol.Text, Palette(0xf4eafc, 0x35204b));
        ImGui.PushStyleColor(ImGuiCol.TextDisabled, Palette(0xb8a9cd, 0x654e7b));
        ImGui.PushStyleColor(ImGuiCol.WindowBg, Palette(0x201831, 0xf5eefb));
        ImGui.PushStyleColor(ImGuiCol.ChildBg, Palette(0x2b2040, 0xfff8fe));
        ImGui.PushStyleColor(ImGuiCol.PopupBg, Palette(0x2b2040, 0xfff8fe));
        ImGui.PushStyleColor(ImGuiCol.Border, Palette(0x47345e, 0xd5b9e8));
        ImGui.PushStyleColor(ImGuiCol.FrameBg, Palette(0x47345e, 0xedddf6));
        ImGui.PushStyleColor(ImGuiCol.Button, Palette(0x512b65, 0xefd0f4));
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, Palette(0x713d83, 0xe4b7f1));
        ImGui.PushStyleColor(ImGuiCol.ButtonActive, Palette(0x8a4c99, 0xdba4ec));
        ImGui.PushStyleColor(ImGuiCol.Header, Palette(0x512b65, 0xefd0f4));
        ImGui.PushStyleColor(ImGuiCol.HeaderHovered, Palette(0x713d83, 0xe4b7f1));
        ImGui.PushStyleColor(ImGuiCol.HeaderActive, Palette(0x8a4c99, 0xdba4ec));
        ImGui.PushStyleColor(ImGuiCol.CheckMark, Palette(0xffb0dd, 0x772962));
    }

    private void DrawSidebar()
    {
        ImGui.PushStyleColor(ImGuiCol.ChildBg, Palette(0x181226, 0xeadcf5));
        ImGui.BeginChild("navigation", new Vector2(Math.Min(232, ImGui.GetContentRegionAvail().X * .28f), 0),
            false, ImGuiWindowFlags.AlwaysUseWindowPadding);
        ImGui.PopStyleColor();
        if (settings.ActiveTheme == BoardTheme.Retrowave) DrawRetrowaveSurface(true);
        ImGui.Dummy(new Vector2(0, 10));
        var profileOrigin = ImGui.GetCursorScreenPos();
        DrawHouseIcon(ImGui.GetWindowDrawList(), profileOrigin + new Vector2(22, 22));
        ImGui.Dummy(new Vector2(44, 44));
        ImGui.SameLine();
        ImGui.BeginGroup();
        ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + ImGui.GetContentRegionAvail().X);
        ImGui.SetWindowFontScale(1.25f);
        ImGui.TextColored(Palette(0xffb0dd, 0x772962), player.CharacterName);
        ImGui.SetWindowFontScale(1f);
        ImGui.TextDisabled($"Home Server: {homeName}");
        ImGui.PopTextWrapPos();
        ImGui.EndGroup();
        ImGui.Dummy(new Vector2(0, 14));
        for (var index = 0; index < Pages.Length; index++)
        {
            var active = page == index;
            ImGui.PushStyleColor(ImGuiCol.Button, active ? Palette(0x512b65, 0xefd0f4) : Vector4.Zero);
            ImGui.PushStyleColor(ImGuiCol.Text, active ? Palette(0xffb0dd, 0x652351) : Palette(0xc2afd6, 0x6c537e));
            if (ImGui.Button(Pages[index], new Vector2(-1, 44))) page = index;
            ImGui.PopStyleColor(2);
        }
        ImGui.EndChild();
    }

    private void DrawPlots(DateTimeOffset now)
    {
        var snapshot = cache.GetValueOrDefault(chosenWorld);
        var current = snapshot.Data;
        var districts = current?.Districts ?? Array.Empty<District>();
        ImGui.SetNextItemWidth(Math.Min(225, ImGui.GetContentRegionAvail().X * .48f));
        var worldName = worlds.FirstOrDefault(world => world.Id == chosenWorld)?.Name
            ?? (chosenWorld == homeWorld ? homeName : chosenWorld.ToString());
        if (ImGui.BeginCombo("##World", string.IsNullOrEmpty(worldName) ? "Select world" : worldName))
        {
            if (ImGui.Selectable("Home World · " + homeName, chosenWorld == homeWorld)) SelectWorld(homeWorld);
            foreach (var world in worlds)
                if (world.Id != homeWorld && ImGui.Selectable(world.Name, chosenWorld == world.Id)) SelectWorld(world.Id);
            ImGui.EndCombo();
        }
        ImGui.SameLine();
        DrawDistrictFilter(districts);
        Filter("Size", ref size, "All sizes", "S", "M", "L");
        ImGui.SameLine();
        Filter("Eligibility", ref eligibility, "All buyers", "Personal", "Free Company");
        ImGui.SameLine();
        Filter("Sort", ref sort, "Default", "Fewest entries", "Most entries", "Size", "Price");

        if (ImGui.Button("Refresh") && plotRequest == null && (plotError != null || current == null || now >= snapshot.Fetched.AddSeconds(20)))
        {
            plotError = null;
            worldError = null;
            nextRefresh = default;
            if (worldListRequest == null && worlds.Length == 0) worldListRequest = api.WorldsAsync();
        }
        ImGui.SameLine();
        var lastRefresh = current == null ? "Not yet" : Local(snapshot.Fetched);
        var source = plotRequest != null && requestedWorld == chosenWorld ? "Refreshing…" : "Data: PaissaDB";
        ImGui.TextDisabled($"{source}  |  Last refresh: {lastRefresh}");
        if (worldError != null) ImGui.TextWrapped(worldError);
        if (plotError != null) ImGui.TextWrapped(plotError);

        var rows = districts.Where(district => area == 0 || district.Id == area)
            .SelectMany(district => (district.OpenPlots ?? Array.Empty<Plot>()).Select(plot => (district, plot)))
            .Where(row => (size == 0 || row.plot.Size == size - 1) &&
                (eligibility == 0 || (row.plot.PurchaseSystem & (eligibility == 1 ? 4 : 2)) != 0));
        rows = sort switch
        {
            1 => rows.OrderBy(row => row.plot.LottoEntries ?? int.MaxValue),
            2 => rows.OrderByDescending(row => row.plot.LottoEntries ?? -1),
            3 => rows.OrderBy(row => row.plot.Size),
            4 => rows.OrderBy(row => row.plot.Price),
            _ => rows
        };
        var visible = rows.ToArray();
        if (visible.Length == 0)
        {
            if (current != null) ImGui.TextDisabled("No reported plots match these filters.");
            return;
        }

        var active = visible.FirstOrDefault(row => selected == (row.district.Id, row.plot.WardNumber, row.plot.PlotNumber));
        if (active.plot != null)
            DrawPlotAction(worldName, active.district, active.plot, now);

        if (!ImGui.BeginTable("plots-retrowave", 7, ImGuiTableFlags.RowBg | ImGuiTableFlags.BordersInnerH
            | ImGuiTableFlags.ScrollY | ImGuiTableFlags.ScrollX | ImGuiTableFlags.SizingFixedFit | ImGuiTableFlags.Resizable, new Vector2(0, 0))) return;

        ImGui.TableSetupScrollFreeze(0, 1);
        PlotColumn("Status", "Direct purchase");
        PlotColumn("District / Plot", "The Lavender Beds · 30/60");
        PlotColumn("Size", "Size");
        PlotColumn("Price", "50,000,000 gil");
        PlotColumn("Entries", "Unknown");
        PlotColumn("Eligibility", "Personal / FC");
        PlotColumn("Last Reported", "Dec 02, 2026 03:18");
        ImGui.TableHeadersRow();

        foreach (var (district, plot) in visible)
        {
            var key = (district.Id, plot.WardNumber, plot.PlotNumber);
            var phase = plot.CurrentPhase(now);
            var (label, shade) = phase switch
            {
                1 => ("Open for entry", Palette(0x8cebd9, 0x13695c)),
                2 => ("Results period", Palette(0xffb0dd, 0x8c3c45)),
                3 => ("Next round", Palette(0xc2afd6, 0x6c537e)),
                4 => ("Direct purchase", Palette(0x8cebd9, 0x13695c)),
                _ => ("Unknown", Palette(0xc2afd6, 0x6c537e))
            };
            ImGui.TableNextRow(ImGuiTableRowFlags.None, ImGui.GetTextLineHeight() + 16);
            ImGui.TableNextColumn();
            ImGui.PushStyleColor(ImGuiCol.Text, shade);
            if (ImGui.Selectable($"{label}##{key}", selected == key, ImGuiSelectableFlags.SpanAllColumns))
            {
                if (selected != key) travelError = null;
                selected = key;
            }
            ImGui.PopStyleColor();
            var ticket = FindTicket(district.Id, plot);
            Column($"{district.Name} · {plot.WardNumber + 1}/{plot.PlotNumber + 1}");
            if (ticket != null)
                ImGui.TextColored(Palette(0xffb0dd, 0x772962), "Entered");
            Column(plot.Size switch { 0 => "S", 1 => "M", 2 => "L", _ => "?" });
            Column(plot.Price.ToString("N0", CultureInfo.InvariantCulture) + " gil");
            Column(plot.LottoEntries?.ToString() ?? "Unknown");
            Column((plot.PurchaseSystem & 6) switch { 2 => "FC", 4 => "Personal", 6 => "Personal / FC", _ => "Unknown" });
            Column(plot.LastUpdatedTime is > 0 and <= 253402300799
                ? Local(DateTimeOffset.FromUnixTimeSeconds((long)plot.LastUpdatedTime)) : "Unknown");
        }
        ImGui.EndTable();
    }

    private void DrawDistrictFilter(District[] districts)
    {
        const string iconSpace = "       ";
        var current = districts.FirstOrDefault(district => district.Id == area);
        ImGui.SetNextItemWidth(Math.Min(225, ImGui.GetContentRegionAvail().X));
        var origin = ImGui.GetCursorScreenPos();
        var height = ImGui.GetFrameHeight();
        var parentDraw = ImGui.GetWindowDrawList();
        var expanded = ImGui.BeginCombo("##District", iconSpace + (current?.Name ?? "All districts"));
        DistrictIcon(parentDraw, origin + new Vector2(17, height / 2), current?.Name);

        if (!expanded) return;
        DistrictOption(0, "All districts", null);
        foreach (var district in districts)
            DistrictOption(district.Id, district.Name, district.Name);
        ImGui.EndCombo();

        void DistrictOption(int id, string label, string? icon)
        {
            ImGui.PushID(id);
            if (ImGui.Selectable(iconSpace + label, area == id, ImGuiSelectableFlags.None, new Vector2(0, height)))
            {
                area = id;
                selected = null;
                travelError = null;
            }
            var item = ImGui.GetItemRectMin();
            DistrictIcon(ImGui.GetWindowDrawList(), item + new Vector2(13, height / 2), icon);
            ImGui.PopID();
        }
    }

    private void DistrictIcon(ImDrawListPtr draw, Vector2 center, string? name)
    {
        var accent = name switch
        {
            "Mist" => Palette(0x9fe5ff, 0x225d85),
            "The Lavender Beds" or "Lavender Beds" => Palette(0xc8f3a5, 0x42661c),
            "The Goblet" => Palette(0xffcb92, 0x80450f),
            "Shirogane" => Palette(0xffacd0, 0x902954),
            "Empyreum" => Palette(0xc9bbff, 0x5d418d),
            _ => Palette(0xe4ccfb, 0x674781)
        };
        var ink = ImGui.ColorConvertFloat4ToU32(accent);

        void Line(float x1, float y1, float x2, float y2) =>
            draw.AddLine(center + new Vector2(x1, y1), center + new Vector2(x2, y2), ink, 1.4f);

        switch (name)
        {
            case "Mist":
                for (var y = -4; y <= 4; y += 4)
                {
                    Line(-7, y + 1, -3, y - 1);
                    Line(-3, y - 1, 2, y + 1);
                    Line(2, y + 1, 7, y - 1);
                }
                break;
            case "The Lavender Beds":
            case "Lavender Beds":
                draw.AddTriangleFilled(center + new Vector2(0, -7), center + new Vector2(-6, 3),
                    center + new Vector2(6, 3), ink);
                Line(0, 3, 0, 7);
                break;
            case "The Goblet":
                Line(-6, -6, 6, -6);
                Line(-6, -6, -4, 0);
                Line(6, -6, 4, 0);
                Line(-4, 0, 4, 0);
                Line(0, 0, 0, 6);
                Line(-4, 6, 4, 6);
                break;
            case "Shirogane":
                Line(-7, -6, 7, -6);
                Line(-6, -2, 6, -2);
                Line(-4, -6, -4, 7);
                Line(4, -6, 4, 7);
                break;
            case "Empyreum":
                Line(-7, 5, -2, -4);
                Line(-2, -4, 1, 1);
                Line(1, 1, 4, -6);
                Line(4, -6, 8, 5);
                Line(-7, 5, 8, 5);
                break;
            default:
                for (var y = -3; y <= 3; y += 6)
                    for (var x = -3; x <= 3; x += 6)
                        draw.AddRectFilled(center + new Vector2(x - 2, y - 2),
                            center + new Vector2(x + 2, y + 2), ink, 1);
                break;
        }
    }

    private static string Local(DateTimeOffset time) => time.ToLocalTime().ToString("MMM dd, yyyy HH:mm", CultureInfo.InvariantCulture);
    private static void PlotColumn(string label, string sample)
    {
        var width = Math.Max(ImGui.CalcTextSize(label).X, ImGui.CalcTextSize(sample).X);
        ImGui.TableSetupColumn(label, ImGuiTableColumnFlags.WidthFixed, width + ImGui.GetFontSize() * .6f);
    }

    private static void Column(string value) { ImGui.TableNextColumn(); ImGui.TextUnformatted(value); }
    private static void Filter(string id, ref int value, params string[] labels)
    {
        ImGui.SetNextItemWidth(Math.Min(135, ImGui.GetContentRegionAvail().X));
        ImGui.Combo("##" + id, ref value, labels, labels.Length);
    }

    private Ticket? FindTicket(int district, Plot plot) => settings.Tickets.FirstOrDefault(ticket =>
        ticket.Character == character && ticket.World == chosenWorld && ticket.District == district
        && ticket.Ward == plot.WardNumber && ticket.Plot == plot.PlotNumber
        && (plot.DrawAt == null || ticket.DrawAt == plot.DrawAt));

    private void DrawPlotAction(string worldName, District district, Plot plot, DateTimeOffset now)
    {
        ImGui.TextWrapped($"{worldName} · {district.Name} · Ward {plot.WardNumber + 1}, Plot {plot.PlotNumber + 1}");
        var drawAt = plot.DrawAt;
        var entered = FindTicket(district.Id, plot) != null;
        var canMark = !entered && plot.Lottery && drawAt.HasValue && now < drawAt.Value.AddDays(4);
        ImGui.BeginDisabled(!canMark);
        if (ImGui.Button(entered ? "Entered" : "Mark as entered") && drawAt is { } draw)
        {
            settings.Tickets.Add(new Ticket
            {
                Character = character, World = chosenWorld, WorldName = worldName, District = district.Id,
                DistrictName = district.Name, Ward = plot.WardNumber, Plot = plot.PlotNumber, DrawAt = draw
            });
            nextReminder = default;
            Save();
        }
        ImGui.EndDisabled();

        ImGui.SameLine();
        if (ImGui.Button("Go to"))
            travelError = GoToPlot(worldName, district.Name, plot.WardNumber, plot.PlotNumber);
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("Travel to this plot with Lifestream");
        if (travelError != null)
        {
            ImGui.PushStyleColor(ImGuiCol.Text, Palette(0xffa4ac, 0x9a2335));
            ImGui.TextWrapped(travelError);
            ImGui.PopStyleColor();
        }

        if (!entered && plot.Lottery && !canMark)
            ImGui.TextDisabled("A current lottery date is unavailable for this plot.");
    }

    private string? GoToPlot(string world, string district, int ward, int plot)
    {
        var lifestream = plugin.InstalledPlugins.FirstOrDefault(entry =>
            string.Equals(entry.InternalName, "Lifestream", StringComparison.OrdinalIgnoreCase));
        if (lifestream == null || !lifestream.IsLoaded)
        {
            return lifestream == null
                ? "Go to requires the Lifestream plugin. Install and enable Lifestream to travel to this plot."
                : "Go to requires the Lifestream plugin. Enable Lifestream and try again.";
        }

        var route = HousingRoute.Command(world, district, ward, plot);
        return route == null ? "This plot address could not be resolved."
            : !commands.ProcessCommand(route) ? "Lifestream's travel command is unavailable. Reload Lifestream and try again."
            : null;
    }

    private void DrawTickets(DateTimeOffset now)
    {
        var tickets = settings.Tickets.Where(ticket => ticket.Character == character)
            .OrderByDescending(ticket => ticket.DrawAt).ToArray();
        if (tickets.Length == 0) ImGui.TextDisabled("No entries saved for this character.");
        for (var index = 0; index < tickets.Length; index++)
        {
            var ticket = tickets[index];
            ImGui.PushID(index);
            ImGui.BeginChild("ticket", new Vector2(0, ImGui.GetTextLineHeightWithSpacing() * 9 + 20), true, ImGuiWindowFlags.AlwaysUseWindowPadding);
            ImGui.TextColored(Palette(0xffb0dd, 0x772962), $"Entered · {ticket.WorldName}");
            ImGui.TextWrapped($"{ticket.DistrictName} · Ward {ticket.Ward + 1}, Plot {ticket.Plot + 1}");
            ImGui.TextWrapped(now < ticket.DrawAt
                ? $"Results open {Local(ticket.DrawAt)}"
                : ticket.ResultsOpen(now) ? $"Results period ends {Local(ticket.ResultsEnd)}" : "Results period ended");
            if (now < ticket.DrawAt)
                ImGui.TextDisabled($"Results in {Countdown(ticket.DrawAt - now)}");
            else if (ticket.ResultsOpen(now))
                ImGui.TextColored(Palette(0xffb0dd, 0x772962), $"Claim window closes in {Countdown(ticket.ResultsEnd - now)}");
            DrawLotteryNumber(ticket);
            DrawTotalEntries(ticket, now);
            if (ImGui.Button("Remove entry"))
            {
                settings.Tickets.Remove(ticket);
                if (editingLotteryNumber == ticket) editingLotteryNumber = null;
                if (entryTravelTicket == ticket) entryTravelTicket = null;
                if (entryRefreshTicket == ticket) entryRefreshTicket = null;
                Save();
            }
            ImGui.SameLine();
            if (ImGui.Button("Go to"))
            {
                entryTravelTicket = ticket;
                entryTravelError = GoToPlot(ticket.WorldName, ticket.DistrictName, ticket.Ward, ticket.Plot);
            }
            if (entryTravelTicket == ticket && entryTravelError != null)
                ImGui.TextWrapped(entryTravelError);
            ImGui.EndChild();
            ImGui.PopID();
        }
    }

    private void DrawTotalEntries(Ticket ticket, DateTimeOffset now)
    {
        var snapshot = cache.GetValueOrDefault(ticket.World);
        var count = ticket.TotalEntries(snapshot.Data);
        ImGui.TextUnformatted($"Total Entries: {count?.ToString(CultureInfo.InvariantCulture) ?? "Unknown"}");
        ImGui.SameLine();

        var busy = plotRequest != null;
        var refreshing = busy && requestedWorld == ticket.World;
        var recent = entryRefreshError == null && snapshot.Data != null && now < snapshot.Fetched.AddSeconds(5);
        ImGui.BeginDisabled(busy || recent);
        if (ImGui.Button(refreshing ? "Refreshing…" : "Refresh"))
        {
            entryRefreshTicket = ticket;
            entryRefreshError = null;
            requestedWorld = ticket.World;
            plotRequest = api.WorldAsync(requestedWorld);
        }
        ImGui.EndDisabled();

        if (entryRefreshTicket == ticket && entryRefreshError != null)
            ImGui.TextWrapped(entryRefreshError);
    }

    private void DrawLotteryNumber(Ticket ticket)
    {
        if (editingLotteryNumber != ticket)
        {
            var number = ticket.LotteryNumber?.ToString(CultureInfo.InvariantCulture) ?? "Not entered";
            ImGui.TextUnformatted($"Lottery number: {number}");
            ImGui.SameLine();
            if (ImGui.Button(ticket.LotteryNumber.HasValue ? "Edit number" : "Add number"))
            {
                editingLotteryNumber = ticket;
                lotteryNumberText = ticket.LotteryNumber?.ToString(CultureInfo.InvariantCulture) ?? "";
            }
            return;
        }

        ImGui.SetNextItemWidth(130);
        ImGui.InputTextWithHint("##lottery-number", "Lottery number", ref lotteryNumberText, 11,
            ImGuiInputTextFlags.CharsDecimal);
        var validNumber = int.TryParse(lotteryNumberText, NumberStyles.None, CultureInfo.InvariantCulture, out var numberValue)
            && numberValue > 0;
        ImGui.SameLine();
        ImGui.BeginDisabled(!validNumber && lotteryNumberText.Length != 0);
        if (ImGui.Button("Save number"))
        {
            ticket.LotteryNumber = validNumber ? numberValue : null;
            editingLotteryNumber = null;
            Save();
        }
        ImGui.EndDisabled();
        ImGui.SameLine();
        if (ImGui.Button("Cancel")) editingLotteryNumber = null;
    }

    private void DrawSettings()
    {
        var theme = settings.ActiveTheme;
        ImGui.TextUnformatted("Appearance");
        ImGui.SetNextItemWidth(200);
        if (ImGui.BeginCombo("Theme", theme.ToString()))
        {
            foreach (var option in Enum.GetValues<BoardTheme>())
                if (ImGui.Selectable(option.ToString(), theme == option))
                {
                    settings.Theme = option;
                    Save();
                }
            ImGui.EndCombo();
        }
        Toggle("Show the HUD icon when minimized", settings.Launcher, value => settings.Launcher = value);
        ImGui.Spacing();
        Toggle("Enable lottery reminders", settings.Reminders, value => settings.Reminders = value);
        ImGui.BeginDisabled(!settings.Reminders);
        Toggle("Two days before the draw", settings.TwoDays, value => settings.TwoDays = value);
        Toggle("One day before the draw", settings.OneDay, value => settings.OneDay = value);
        Toggle("When the results period begins", settings.Results, value => settings.Results = value);
        ImGui.EndDisabled();
    }

    private void Toggle(string label, bool value, Action<bool> set)
    {
        if (!ImGui.Checkbox(label, ref value)) return;
        set(value);
        nextReminder = default;
        Save();
    }

    private void Remind(DateTimeOffset now)
    {
        if (!settings.Reminders) return;
        foreach (var ticket in settings.Tickets)
        {
            if (ticket.Character != character || now >= ticket.ResultsEnd) continue;
            var due = (settings.TwoDays && now >= ticket.DrawAt.AddDays(-2) ? 1 : 0)
                | (settings.OneDay && now >= ticket.DrawAt.AddDays(-1) ? 2 : 0)
                | (settings.Results && now >= ticket.DrawAt ? 4 : 0);
            if ((due & ~ticket.Delivered) == 0) continue;
            var message = now >= ticket.DrawAt ? "The results period is open." : $"Draw begins {Local(ticket.DrawAt)}.";
            notifications.AddNotification(new Notification
            {
                Title = "Plotlight · My Entries",
                Content = $"{ticket.DistrictName}, Ward {ticket.Ward + 1}, Plot {ticket.Plot + 1}. {message}"
            });
            ticket.Delivered |= due;
            Save();
        }
    }

    internal static string Countdown(TimeSpan remaining)
    {
        if (remaining.TotalMinutes < 1) return "less than 1 min";
        if (remaining.Days > 0) return $"{remaining.Days}d {remaining.Hours}h {remaining.Minutes}m";
        if (remaining.Hours > 0) return $"{remaining.Hours}h {remaining.Minutes}m";
        return $"{remaining.Minutes}m";
    }

    private void DrawLauncher(DateTimeOffset now)
    {
        const float side = 44;
        var viewport = ImGui.GetMainViewport();
        var margin = new Vector2(4);
        var min = viewport.WorkPos + margin;
        var max = Vector2.Max(min, viewport.WorkPos + viewport.WorkSize - new Vector2(side + 4));
        var position = Vector2.Clamp(new Vector2(settings.LauncherX ?? max.X - 30, settings.LauncherY ?? max.Y - 100), min, max);
        ImGui.SetNextWindowPos(position, ImGuiCond.Always);
        ImGui.SetNextWindowSize(new Vector2(side), ImGuiCond.Always);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, Vector2.Zero);
        if (ImGui.Begin("###HousingBoard.Launcher", ImGuiWindowFlags.NoDecoration | ImGuiWindowFlags.NoBackground
            | ImGuiWindowFlags.NoSavedSettings | ImGuiWindowFlags.NoMove | ImGuiWindowFlags.NoDocking))
        {
            ImGui.InvisibleButton("House", new Vector2(side));
            if (ImGui.IsItemActivated()) { dragging = false; dragOrigin = position; }
            if (ImGui.IsItemActive() && ImGui.IsMouseDragging(ImGuiMouseButton.Left))
            {
                dragging = true;
                var target = Vector2.Clamp(dragOrigin + ImGui.GetMouseDragDelta(), min, max);
                settings.LauncherX = target.X;
                settings.LauncherY = target.Y;
            }
            if (ImGui.IsItemDeactivated())
            {
                if (dragging) Save();
                else if (ImGui.IsItemHovered()) Open();
            }
            var resultsAvailable = settings.Tickets.Any(ticket => ticket.Character == character && ticket.ResultsOpen(now));
            if (ImGui.IsItemHovered() && !dragging)
                ImGui.SetTooltip(resultsAvailable
                    ? "Lottery results are available · Open Plotlight"
                    : "Open Plotlight · Drag to move");

            var draw = ImGui.GetWindowDrawList();
            var center = position + new Vector2(side / 2);
            DrawHouseIcon(draw, center);
            if (resultsAvailable)
            {
                var badge = center + new Vector2(15, -15);
                draw.AddCircleFilled(badge, 6, Ink(0x21182d));
                draw.AddCircleFilled(badge, 4, Ink(0xffcb70));
            }
        }
        ImGui.End();
        ImGui.PopStyleVar();
    }

    private void DrawHouseIcon(ImDrawListPtr draw, Vector2 center)
    {
        const float radius = 20;
        for (var offset = -19; offset <= 19; offset++)
        {
            var width = MathF.Sqrt(radius * radius - offset * offset);
            var mix = (offset + 19) / 38f;
            var shade = mix < .5f
                ? Vector4.Lerp(Color(0x9962ee), Color(0xff79c5), mix * 2)
                : Vector4.Lerp(Color(0xff79c5), Color(0xffba82), mix * 2 - 1);
            var y = center.Y + offset;
            draw.AddRectFilled(new Vector2(center.X - width, y), new Vector2(center.X + width, y + 1),
                ImGui.ColorConvertFloat4ToU32(shade));
        }
        draw.AddCircle(center + new Vector2(0, .5f), radius, 0xcffff0ff, 40, 1.5f);
        const uint white = 0xffffffff;
        draw.AddTriangleFilled(center + new Vector2(-11, -1), center + new Vector2(0, -11), center + new Vector2(11, -1), white);
        draw.AddRectFilled(center + new Vector2(-7, -1), center + new Vector2(7, 9), white, 1);
        draw.AddRectFilled(center + new Vector2(-2, 3), center + new Vector2(2, 9), ImGui.ColorConvertFloat4ToU32(Color(0xff79c5)));
    }

    public void Dispose()
    {
        plugin.UiBuilder.Draw -= Draw;
        plugin.UiBuilder.OpenMainUi -= Open;
        plugin.UiBuilder.OpenConfigUi -= OpenSettings;
        commands.RemoveHandler("/plotlight");
        commands.RemoveHandler("/housingboard");
        api.Dispose();
    }
}



























