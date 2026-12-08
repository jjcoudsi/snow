// Snow.Sim story (W2-08): string ids the legacy run sends. Ids marked NEW are not in strings/en.json yet;
// the English after each is today's literal from SnowGame*.cs, for the writer to add (M1-03 deletes the
// legacy ones with LegacyRun). Senders are name.* key suffixes (vince, tess, dex, pike, scanner) or
// customer ids; drop, stash and spot args are ids for the HUD to name.
namespace Snow.Sim.Story
{
  public static class LegacyText
  {
    // ---- senders ----
    public const string Vince = "vince", Tess = "tess";

    // ---- texts ----
    /// <summary>NEW. "Your uncle Ray owed us {total:money}. You inherit it. First {amount:money} due day {day:int} at {time:clock}."</summary>
    public const string VinceInherit = "legacy.vince.inherit";
    /// <summary>NEW. "Cousin! Marco at the docks sells bricks. Pack them into Snowcap six-packs at the motel bench. Your jobs are in the Jobs app: the compass follows the one you pick."</summary>
    public const string TessIntro = "legacy.tess.intro";
    /// <summary>NEW. "{amount:money} tonight at 10. Don't be short."</summary>
    public const string VinceDueTonight = "legacy.vince.dueTonight";
    /// <summary>NEW. "Next {amount:money} on day {day:int}."</summary>
    public const string VinceNext = "legacy.vince.next";
    /// <summary>NEW. "People know your name now. Dex, on the corner by the Snowcap depot, might work for you."</summary>
    public const string TessDex = "legacy.tess.dex";
    /// <summary>NEW. "Keeping all the product in one stash draws heat. The garage would spread it out. Laundered cash buys it."</summary>
    public const string TessGarage = "legacy.tess.garage";
    /// <summary>NEW. "You blacked out. I dragged you home. Your bag is empty and {amount:money} is gone."</summary>
    public const string TessBlackout = "legacy.tess.blackout";
    /// <summary>Exists: cust.order {count} {mix:int} {place} {time:clock}.</summary>
    public const string CustOrder = "cust.order";

    // ---- end of run (endText) ----
    /// <summary>NEW. "Vince came to collect. You were {amount:money} short."</summary>
    public const string EndDebtShort = "legacy.end.debtShort";
    /// <summary>NEW. "Busted. Three strikes and Bayview PD has your name."</summary>
    public const string EndBustedSearch = "legacy.end.bustedSearch";
    /// <summary>NEW. "Busted. The raid was the last straw."</summary>
    public const string EndBustedRaid = "legacy.end.bustedRaid";
    /// <summary>NEW. "Debt cleared. Bayview runs on Snowcap now."</summary>
    public const string EndWon = "legacy.end.won";

    // ---- jobs (title / sub) ----
    /// <summary>NEW. "Clear the {stash:string} stash" / "Raid at {time:clock}"</summary>
    public const string JobRaid = "legacy.job.raid", JobRaidSub = "legacy.job.raid.sub";
    /// <summary>Exist: job.order.title {name} {product}; job.order.sub {count} {mix:int} {place} {time:clock}.</summary>
    public const string JobOrder = "job.order.title", JobOrderSub = "job.order.sub";
    /// <summary>NEW. "Buy bricks from Marco" / "Docks · {amount:money} each"</summary>
    public const string JobBuy = "legacy.job.buy", JobBuySub = "legacy.job.buy.sub";
    /// <summary>NEW. "Pack six-packs" / "{stash:string} bench · hold F" (stash = motel or garage id)</summary>
    public const string JobPack = "legacy.job.pack", JobPackSub = "legacy.job.pack.sub";
    /// <summary>NEW. "Visit Dex" / "Holds {count:int} packs · {amount:money} waiting"</summary>
    public const string JobDex = "legacy.job.dex", JobDexSub = "legacy.job.dex.sub";
    /// <summary>NEW. "Hire Dex as a dealer" / "{amount:money} clean"</summary>
    public const string JobHireDex = "legacy.job.hireDex", JobHireDexSub = "legacy.job.hireDex.sub";
    /// <summary>NEW. "Launder cash" / "Nearest Snowcap machine"</summary>
    public const string JobLaunder = "legacy.job.launder", JobLaunderSub = "legacy.job.launder.sub";
    /// <summary>NEW. "Have {amount:money} by {time:clock}" / "Pay Vince {amount:money} on day {day:int}" / "Cash now {cash:money}"</summary>
    public const string JobDebtToday = "legacy.job.debtToday", JobDebtLater = "legacy.job.debtLater", JobDebtSub = "legacy.job.debt.sub";

    // ---- sound cues (SnowGame sfx ids) ----
    public const string CueBad = "bad", CueWin = "win";
  }
}
