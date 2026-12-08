// PROTOTYPE - NOT FOR PRODUCTION
// Every tuning value of SNOW, ported from the browser prototype's config.js.
// Create an asset with Assets > Create > SNOW > Config and drop it on the SnowGame object to tune live.
using UnityEngine;

namespace Snow
{
  [CreateAssetMenu(menuName = "SNOW/Config", fileName = "SnowConfig")]
  public class SnowConfig : ScriptableObject
  {
    public int seed = 1;
    [Range(0f, 1f)] public float volume = 0.5f;
    [Range(60f, 900f)] public float daySeconds = 180f;  // real seconds for one day, 08:00 to 22:00
    [Range(3f, 14f)] public int days = 7;
    [Range(2f, 10f)] public float walkSpeed = 4.6f;
    [Range(4f, 14f)] public float sprintSpeed = 7.8f;
    [Range(1f, 6f)] public float crouchSpeed = 2.4f;
    [Range(5f, 120f)] public float groundAccel = 38f;  // m/s^2 towards the wished speed on the ground
    [Range(0f, 60f)] public float airAccel = 9f;  // m/s^2 in the air
    [Range(1f, 30f)] public float friction = 10f;  // ground friction when no key is held
    [Range(2f, 12f)] public float jumpSpeed = 5.6f;
    [Range(5f, 40f)] public float gravity = 17f;
    [Range(1.2f, 2f)] public float eyeHeight = 1.65f;
    [Range(0.6f, 1.5f)] public float crouchHeight = 1.05f;
    [Range(0f, 0.15f)] public float headBob = 0.045f;  // metres of bob at full sprint
    [Range(60f, 100f)] public float fov = 78f;
    [Range(0f, 20f)] public float sprintFov = 8f;  // degrees added while sprinting
    [Range(0.0005f, 0.006f)] public float mouseSens = 0.0022f;
    [Range(0.5f, 5f)] public float keyTurn = 2.4f;  // radians per second for arrow-key turning
    [Range(20f, 300f)] public float health = 100f;
    [Range(0f, 20f)] public float regenDelay = 5f;  // seconds after a hit before health returns
    [Range(0f, 60f)] public float regenRate = 12f;  // health per second
    [Range(2f, 20f)] public int carryPacks = 6;
    [Range(12f, 72f)] public int carryCans = 24;
    [Range(0f, 2000f)] public float startCash = 400f;
    [Range(1.5f, 6f)] public float reach = 3.2f;  // metres you can interact from
    [Range(5f, 100f)] public float pistolDamage = 34f;
    [Range(0.05f, 1f)] public float pistolRate = 0.22f;  // seconds between shots
    [Range(4f, 30f)] public int pistolMag = 12;
    [Range(0.3f, 4f)] public float reloadSecs = 1.3f;
    [Range(0f, 0.08f)] public float pistolSpread = 0.012f;  // radians, plus movement spread
    [Range(0f, 0.12f)] public float recoil = 0.035f;  // radians of kick per shot
    [Range(1f, 100f)] public float punchDamage = 18f;
    [Range(0.1f, 2f)] public float punchRate = 0.45f;
    [Range(50f, 600f)] public float brickPrice = 180f;
    [Range(6f, 24f)] public int cansPerBrick = 12;
    [Range(0f, 20f)] public float sodaCost = 3f;
    [Range(0f, 50f)] public float priceBase = 10f;
    [Range(10f, 120f)] public float priceSpecial = 42f;
    [Range(0.3f, 5f)] public float packSecs = 1.3f;
    [Range(0.4f, 1f)] public float launderRate = 0.8f;
    [Range(100f, 2000f)] public float launderCap = 450f;
    [Range(200f, 4000f)] public float garagePrice = 900f;
    [Range(100f, 2000f)] public float dealerPrice = 350f;
    [Range(0f, 10f)] public int dealerRep = 3;
    [Range(0f, 0.6f)] public float dealerCut = 0.25f;
    [Range(3f, 60f)] public float dealerSellSecs = 12f;
    [Range(2f, 30f)] public int dealerStock = 10;
    [Range(0f, 1f)] public float dealerArrest = 0.3f;
    [Range(100f, 2000f)] public float bribePrice = 400f;
    [Range(10f, 100f)] public float bribeHeat = 50f;
    [Range(0f, 1f)] public float deathCashLoss = 0.3f;  // share of dirty cash lost when you black out
    [Range(2f, 60f)] public float orderGapMin = 10f;
    [Range(4f, 90f)] public float orderGapMax = 20f;
    [Range(1f, 8f)] public float orderHours = 3.5f;
    [Range(1f, 6f)] public int maxOrders = 3;
    [Range(0f, 5000f)] public float debtDay2 = 500f;
    [Range(0f, 8000f)] public float debtDay4 = 1500f;
    [Range(0f, 10000f)] public float debtDay6 = 2500f;
    [Range(0f, 15000f)] public float debtDay7 = 3500f;
    [Range(0f, 10f)] public float copsStart = 3f;  // foot patrols on day 1
    [Range(0f, 3f)] public float copsPerDay = 0.5f;
    [Range(1f, 20f)] public int copMax = 9;
    [Range(0.5f, 5f)] public float copWalk = 1.8f;
    [Range(2f, 10f)] public float copRun = 5.6f;
    [Range(20f, 300f)] public float copHealth = 100f;
    [Range(5f, 50f)] public float copSight = 20f;  // metres
    [Range(15f, 90f)] public float copFov = 55f;  // degrees each side
    [Range(0.2f, 4f)] public float copFireRate = 1.1f;  // seconds between cop shots
    [Range(1f, 50f)] public float copDamage = 11f;
    [Range(0f, 1f)] public float copAccuracy = 0.55f;  // hit chance at close range, standing still
    [Range(1f, 30f)] public float backupSecs = 5f;
    [Range(5f, 200f)] public float suspRate = 55f;  // per second, seen close with product
    [Range(0f, 100f)] public float suspDeal = 70f;
    [Range(0f, 100f)] public float suspGun = 20f;  // per second, seen holding a gun
    [Range(1f, 100f)] public float suspDecay = 16f;
    [Range(3f, 30f)] public float noticeRange = 11f;  // metres: cops notice product on you this close
    [Range(1f, 20f)] public float loseSecs = 6f;  // seconds out of sight to lose a chase
    [Range(0f, 1f)] public float searchSkill = 0.95f;
    [Range(1f, 6f)] public int strikes = 3;
    [Range(0f, 10f)] public float heatPerSpecial = 1.6f;
    [Range(0f, 2f)] public float heatStoredHour = 0.12f;
    [Range(0f, 100f)] public float heatNightDecay = 30f;
    [Range(30f, 200f)] public float raidLine = 100f;
    [Range(0f, 6f)] public float raidWarning = 2f;
  }
}
