// PROTOTYPE - NOT FOR PRODUCTION
// Plain data for SNOW's run: stashes, orders, jobs, police and interaction spots.
using System.Collections.Generic;
using UnityEngine;

namespace Snow
{
  public class Stash { public bool owned; public int cans; public List<int> packs = new List<int>(); public float heat; }

  public class Spot
  {
    public string id, kind, name; public Vector3 pos; public float y = 1.5f;
    public Person model; public Transform cans; public Order order;
  }

  public class Drop { public string id, name; public Vector3 pos; }

  public class Order
  {
    public int id, packs, min; public float due; public PersonLook cust; public Drop drop; public Person model;
  }

  public class Job
  {
    public string id, title, sub; public bool hasTarget, hot; public Vector3 target; public float targetY = 1.5f;
  }

  public class Cop
  {
    public Vector3 pos, target, raidTo; public float yaw, hp, fireT, downT, flank, lost; public string mode = "patrol";
    public Person model; public float fall, flinch, flinchYaw; public bool tumbling;
  }

  public class Raid { public string stash; public float at; public List<Cop> squad = new List<Cop>(); }

  public class Dealer { public bool hired, jailed; public List<int> stock = new List<int>(); public int box; public float timer; }

  public class Text { public string from, msg, time; public int day; }

  public class Note { public string msg; public Color color; public float t; }

  public class DayStats { public int sold, earned, laundered, spent, seized, dealer; }

  public class Effect
  {
    public GameObject go; public float t; public Vector3 vel; public bool physics;
    public LineRenderer line; public Vector3 from, to; public float travelled;  // a moving tracer streak when line is set
  }
}
