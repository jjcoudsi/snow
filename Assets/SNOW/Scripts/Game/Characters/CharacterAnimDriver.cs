// PROTOTYPE - NOT FOR PRODUCTION
// Drives one rigged character's Animator from Person's existing calls (Animate(speed, dt), aiming) plus
// SetTalking / SetHandsUp / Hit / SetDead. Priority and change detection live in Sim RigPose (tested), so each
// frame costs one Resolve and Animator.Set* calls only for values that changed. No allocation per frame.
// Parameters (names in Sim RigParams; the controller from SNOW/Build Character Animator has them):
//   Locomotion float (0 idle, 1 walk, 2 run), Talk / HandsUp / Aim / Dead bool, Hit trigger.
using Snow.Sim;
using UnityEngine;

namespace Snow
{
  public sealed class CharacterAnimDriver
  {
    static readonly int LocomotionId = Animator.StringToHash(RigParams.Locomotion);
    static readonly int TalkId = Animator.StringToHash(RigParams.Talk);
    static readonly int HandsUpId = Animator.StringToHash(RigParams.HandsUp);
    static readonly int AimId = Animator.StringToHash(RigParams.Aim);
    static readonly int DeadId = Animator.StringToHash(RigParams.Dead);
    static readonly int HitId = Animator.StringToHash(RigParams.Hit);

    /// <summary>Seconds the Locomotion value takes to settle (smooths NavMesh speed jitter).</summary>
    const float LocomotionDamp = 0.12f;

    readonly Animator _anim;
    readonly float _walk, _run;
    RigPose _pose;
    float _shown;   // Locomotion value currently in the Animator (damped toward _pose.Locomotion)

    public Animator Animator => _anim;

    public CharacterAnimDriver(Animator anim, float walkSpeed, float runSpeed)
    {
      _anim = anim; _walk = walkSpeed; _run = runSpeed;
      _pose.Reset();
    }

    public bool Dead => _pose.DeadWish;

    public void SetTalking(bool on) { _pose.Talking = on; }
    public void SetHandsUp(bool on) { _pose.HandsUpWish = on; }
    public void SetDead(bool on) { _pose.DeadWish = on; }
    public void Hit() { _pose.Hit(); }

    /// <summary>Back to standing idle (pooled models being reused).</summary>
    public void ResetPose()
    {
      _pose.Reset(); _shown = 0;
      if (_anim != null && _anim.isActiveAndEnabled && _anim.runtimeAnimatorController != null) { _anim.Rebind(); _anim.Update(0f); }
    }

    /// <summary>Call once per frame with the ground speed in m/s (from the NavMesh agent or our own steering).</summary>
    public void Tick(float speed, bool aiming, float dt)
    {
      if (_anim == null || !_anim.isActiveAndEnabled) return;
      _pose.Speed = speed; _pose.Aiming = aiming;
      _pose.Resolve(_walk, _run);
      if (_pose.FlagsChanged)
      {
        _anim.SetBool(DeadId, _pose.Dead);
        _anim.SetBool(HandsUpId, _pose.HandsUp);
        _anim.SetBool(AimId, _pose.Aim);
        _anim.SetBool(TalkId, _pose.Talk);
      }
      if (_pose.FireHit) _anim.SetTrigger(HitId);
      float target = _pose.Locomotion;
      if (_shown != target)
      {
        float k = dt <= 0f ? 1f : 1f - Mathf.Exp(-dt / LocomotionDamp);
        _shown = Mathf.Abs(target - _shown) < 0.005f ? target : Mathf.Lerp(_shown, target, k);
        _anim.SetFloat(LocomotionId, _shown);
      }
    }
  }
}
