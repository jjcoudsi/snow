// Snow.Sim UI (M1-16): string ids the UI models hand to views. Views resolve them with Loc; the models
// never hold player-facing text (ARCHITECTURE §5, D43). Three reasons borrow an existing id until the
// writer adds their own (requested: ui.slot.autoLoadOnly, ui.save.blocked.raid, ui.save.blocked.busy).
namespace Snow.Sim.UI
{
  public static class UiIds
  {
    // Phone apps (GAME_PLAN 11.2)
    public const string AppTexts = "ui.phone.app.texts";
    public const string AppMap = "ui.phone.app.map";
    public const string AppContacts = "ui.phone.app.contacts";
    public const string AppStash = "ui.phone.app.stash";
    public const string AppSettings = "ui.phone.app.settings";

    // Main menu
    public const string MenuContinue = "ui.menu.continue";
    public const string MenuNewGame = "ui.menu.newGame";
    public const string MenuLoad = "ui.menu.load";
    public const string MenuSettings = "ui.menu.settings";
    public const string MenuQuit = "ui.menu.quit";

    // Pause
    public const string PauseResume = "ui.pause.resume";
    public const string PauseSave = "ui.pause.save";
    public const string PauseLoad = "ui.pause.load";
    public const string PauseSettings = "ui.pause.settings";
    public const string PauseQuitMenu = "ui.pause.quitMenu";
    public const string PauseQuitDesktop = "ui.pause.quitDesktop";

    // Slots and confirms
    public const string SlotManual = "ui.slot.manual";
    public const string SlotAuto = "ui.slot.auto";
    public const string SlotEmpty = "ui.slot.empty";
    public const string LoadNone = "ui.load.none";
    public const string SaveOverwrite = "ui.save.overwrite";
    public const string LoadConfirm = "ui.load.confirm";
    public const string NewGameConfirm = "ui.newGame.confirm";
    public const string QuitConfirm = "ui.quit.confirm";
    public const string QuitMenuConfirm = "ui.quitMenu.confirm";
    public const string ConfirmYes = "ui.confirm.yes";
    public const string ConfirmNo = "ui.confirm.no";
    /// <summary>Autosave rows in Save mode. Borrows "ui.slot.auto" until "ui.slot.autoLoadOnly" exists.</summary>
    public const string SlotAutoLoadOnly = SlotAuto;

    // Settings shell tabs
    public const string SettingsControls = "ui.settings.tab.controls";
    public const string SettingsAudio = "ui.settings.tab.audio";
    public const string SettingsVideo = "ui.settings.tab.video";
    public const string SettingsAccess = "ui.settings.tab.access";

    // Save gate reasons (GAME_PLAN 6.2)
    public const string SaveBlockedStars = "ui.save.blocked.stars";
    public const string SaveBlockedSearch = "ui.save.blocked.search";
    public const string SaveBlockedSale = "ui.save.blocked.sale";
    public const string SaveBlockedTalk = "ui.save.blocked.talk";
    public const string SaveBlockedCaller = "ui.save.blocked.caller";
    public const string SaveBlockedAir = "ui.save.blocked.air";
    /// <summary>A raid squad is out (raids are off in M1). Borrows the search reason until "ui.save.blocked.raid" exists.</summary>
    public const string SaveBlockedRaid = SaveBlockedSearch;
    /// <summary>A result screen is up / the run is not Playing. Borrows the talk reason until "ui.save.blocked.busy" exists.</summary>
    public const string SaveBlockedBusy = SaveBlockedTalk;

    // Hotbar (GAME_PLAN 10: 1 Fists · 2 Pistol · 3 Bag · 4 Cash)
    public const string HotbarFists = "hud.hotbar.fists";
    public const string HotbarPistol = "hud.hotbar.pistol";
    public const string HotbarBag = "hud.hotbar.bag";
    public const string HotbarCash = "hud.hotbar.cash";
    public const string HotbarLocked = "hud.hotbar.locked";

    // Sale panel closes
    public const string SaleClosedSearch = "ui.sale.closed.search";
    public const string SaleClosedStars = "ui.sale.closed.stars";
    public const string SaleClosedHurt = "ui.sale.closed.hurt";
    public const string SaleClosedReach = "ui.sale.closed.reach";
    public const string SaleClosedTooHigh = "ui.sale.closed.tooHigh";
  }
}
