using System;
using System.Collections;
using UnityEngine;
using CastleOfTheD20.Audio;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Core;
using CastleOfTheD20.UI;

namespace CastleOfTheD20.World
{
    /// <summary>
    /// The pirate's own quest, "Powderbeard's Buried Hoard" (2026-12-03): an old long gun on the bluff. Once the
    /// pirate has read Powderbeard's chart (<see cref="PowderbeardChart"/>) the gun can be laid with the aim panel
    /// (<see cref="CannonAimUI"/>: yaw, elevation, a live trajectory arc) and fired. The aim sets the attack DC
    /// (<see cref="CannonBallistics.DcForAim"/>); a hit bursts the sea wall on the hidden cove and its chest.
    /// The firing solution (muzzle speed, the yaw and elevation that hit the wall) is data, solved from the
    /// scene by <see cref="SolveForTarget"/>. The open state is a story flag.
    /// </summary>
    public class PowderbeardCannon : Interactable
    {
        /// <summary>Story flag set once the pirate has read the chart.</summary>
        public const string ChartReadFlag = "PirateChartRead";

        /// <summary>Story flag set once the sea wall is breached.</summary>
        public const string CoveOpenedFlag = "PirateCoveOpened";

        /// <summary>Shown when no pirate is in the party.</summary>
        public const string NotPirateMessage = "The gun's sights are cut in a sailor's cant.\nOnly a sailor could lay this cannon.";

        /// <summary>Shown to the pirate before the chart has been read.</summary>
        public const string FiringBlindMessage = "You'd be firing blind. Read the chart first.";

        /// <summary>Degrees in one "hand" on the bearing ring (the chart's unit).</summary>
        public const float HandDegrees = 5f;

        /// <summary>Highest elevation the carriage allows.</summary>
        public const float MaxElevation = 40f;

        /// <summary>XP key of the shot.</summary>
        public const string XpKey = "UQ:Pirate:1";

        /// <summary>How a shot ended.</summary>
        public enum ShotResult { Hit, Miss, SureMiss }

        private const string Prompt = "Lay the old cannon";
        private const int ArcPoints = 32;
        private static readonly float[] ElevationChoices = { 18f, 20f, 16f, 22f, 24f, 14f, 26f, 30f, 12f, 34f };

        [Header("Gun")]
        [Tooltip("Turns left/right (yaw about its local Y).")]
        [SerializeField] private Transform pivot;
        [Tooltip("Tips up/down (pitch about its local X).")]
        [SerializeField] private Transform barrel;
        [Tooltip("Where the ball leaves the barrel.")]
        [SerializeField] private Transform muzzle;

        [Header("Target")]
        [SerializeField] private Transform seaWall;
        [Tooltip("The wall's pieces (each flies apart on a hit).")]
        [SerializeField] private Transform[] wallPieces = new Transform[0];
        [Tooltip("Solid colliders that close the cove until the wall is gone.")]
        [SerializeField] private Collider[] blockers = new Collider[0];
        [Tooltip("The reward chest in the cove (hidden until the wall is breached).")]
        [SerializeField] private GameObject rewardChest;

        [Header("Landmarks named on the chart")]
        [SerializeField] private Transform leaningPost;
        [SerializeField] private Transform crowsNest;
        [SerializeField] private Transform rock;

        [Header("Firing solution (SolveForTarget)")]
        [SerializeField] private float muzzleSpeed = 14f;
        [Tooltip("Yaw (degrees from the gun's rest bearing, + = starboard) that hits the wall.")]
        [SerializeField] private float targetYaw;
        [Tooltip("Elevation (degrees) that hits the wall.")]
        [SerializeField] private float targetElevation = 18f;
        [SerializeField] private bool solved;

        private bool opened;
        private bool firing;
        private bool restCaptured;
        private Quaternion pivotRest = Quaternion.identity;
        private Quaternion barrelRest = Quaternion.identity;
        private float restWorldYaw;
        private float yaw;
        private float elevation;
        private Vector3 targetPoint;
        private LineRenderer arc;
        private readonly Vector3[] arcPoints = new Vector3[ArcPoints];
        private Transform ball;
        private static Material arcMaterial;

        public Transform Pivot { get => pivot; set { pivot = value; restCaptured = false; } }
        public Transform Barrel { get => barrel; set { barrel = value; restCaptured = false; } }
        public Transform Muzzle { get => muzzle; set => muzzle = value; }
        public Transform SeaWall { get => seaWall; set => seaWall = value; }
        public Transform[] WallPieces { get => wallPieces; set => wallPieces = value ?? new Transform[0]; }
        public Collider[] Blockers { get => blockers; set => blockers = value ?? new Collider[0]; }
        public GameObject RewardChest { get => rewardChest; set => rewardChest = value; }
        public Transform LeaningPost { get => leaningPost; set => leaningPost = value; }
        public Transform CrowsNest { get => crowsNest; set => crowsNest = value; }
        public Transform Rock { get => rock; set => rock = value; }

        public float MuzzleSpeed => muzzleSpeed;
        public float TargetYaw => targetYaw;
        public float TargetElevation => targetElevation;
        public bool IsSolved => solved;

        /// <summary>Whether the sea wall has been breached.</summary>
        public bool IsOpened => opened;

        /// <summary>Whether a ball is on its way (or its roll is on screen).</summary>
        public bool IsFiring => firing;

        /// <summary>Current yaw (degrees from rest, + = starboard).</summary>
        public float Yaw => yaw;

        /// <summary>Current elevation (degrees).</summary>
        public float Elevation => elevation;

        /// <summary>The wall's centre (what the gun must hit).</summary>
        public Vector3 TargetPoint => targetPoint;

        /// <summary>World yaw of the gun at rest (0 on the sliders).</summary>
        public float RestWorldYaw => restWorldYaw;

        /// <summary>Where the ball leaves the gun now.</summary>
        public Vector3 MuzzlePosition => muzzle != null ? muzzle.position : (barrel != null ? barrel.position : (pivot != null ? pivot.position : transform.position));

        /// <summary>Yaw slider range either side of rest (covers the solution and the landmarks).</summary>
        public float YawRange
        {
            get
            {
                float range = 75f;
                range = Mathf.Max(range, Mathf.Abs(targetYaw) + 20f);
                if (leaningPost != null) range = Mathf.Max(range, Mathf.Abs(BearingOf(leaningPost)) + 20f);
                return Mathf.Min(range, 175f);
            }
        }

        protected override void Awake()
        {
            base.Awake();
            interactionRadius = Mathf.Max(interactionRadius, 3f);
            CaptureRest();
            targetPoint = ComputeTargetPoint();
            if (!solved) SolveForTarget();
            if (StoryFlags.Has(CoveOpenedFlag)) SetOpened();
            else
            {
                promptMessage = Prompt;
                if (rewardChest != null) rewardChest.SetActive(false);
            }
        }

        private void Start()
        {
            if (Application.isPlaying && StoryFlags.Has(ChartReadFlag)) AttachBeacon();
        }

        public override bool CanInteract(PlayerUnit player)
        {
            return !opened && !firing && !CannonAimUI.IsOpen && base.CanInteract(player);
        }

        public override void Interact(PlayerUnit player)
        {
            if (opened || firing || CannonAimUI.IsOpen) return;
            PlayerUnit pirate = ClassQuestActor.Find(player, CharacterClassType.Pirate);
            if (pirate == null)
            {
                LockpickMinigameUI.ShowToast(NotPirateMessage);
                return;
            }
            if (!StoryFlags.Has(ChartReadFlag))
            {
                LockpickMinigameUI.ShowToast(FiringBlindMessage);
                return;
            }
            ClassQuestActor.AnnounceIfCompanion(player, pirate, "takes the gun");
            CannonAimUI.Open(this, pirate);
        }

        /// <summary>The chart has been read: the gun glows as the next thing to use.</summary>
        public void AttachBeacon()
        {
            if (!opened && Application.isPlaying) PickupBeacon.Attach(transform, PickupBeacon.TreasureColor, () => !opened);
        }

        #region Aim

        /// <summary>Lays the gun (yaw from rest, elevation up) and redraws the arc.</summary>
        public void SetAim(float newYaw, float newElevation)
        {
            CaptureRest();
            yaw = Mathf.Clamp(newYaw, -175f, 175f);
            elevation = Mathf.Clamp(newElevation, 0f, MaxElevation);
            ApplyAim(yaw, elevation);
            UpdateArc();
        }

        /// <summary>Where a ball fired now would come down (at the wall centre's height).</summary>
        public Vector3 PredictImpact()
        {
            return CannonBallistics.Impact(MuzzlePosition, restWorldYaw + yaw, elevation, muzzleSpeed, targetPoint.y);
        }

        /// <summary>Ground distance from the predicted impact to the wall centre.</summary>
        public float AimError => CannonBallistics.FlatDistance(PredictImpact(), targetPoint);

        /// <summary>DC of a shot fired now (<see cref="CannonBallistics.SureMiss"/> when it cannot hit).</summary>
        public int AimDc => CannonBallistics.DcForAim(AimError);

        /// <summary>Bearing of a landmark from the gun, in slider degrees (+ = starboard).</summary>
        public float BearingOf(Transform mark)
        {
            if (mark == null) return 0f;
            Vector3 from = pivot != null ? pivot.position : transform.position;
            return Mathf.DeltaAngle(restWorldYaw, CannonBallistics.YawTo(from, mark.position));
        }

        /// <summary>Shows or hides the trajectory arc.</summary>
        public void ShowArc(bool on)
        {
            if (on && arc == null) BuildArc();
            if (arc != null) arc.enabled = on;
            if (on) UpdateArc();
        }

        /// <summary>
        /// Works out the firing solution from the scene: the yaw that points the muzzle at the wall centre and a
        /// whole-degree elevation, with the muzzle speed that lands the ball exactly there. Restores the gun's
        /// rest pose afterwards. Called by the station wiring (and on Awake if it never ran).
        /// </summary>
        public void SolveForTarget()
        {
            restCaptured = false;
            CaptureRest();
            targetPoint = ComputeTargetPoint();
            if (seaWall == null) return;

            float bestYaw = Mathf.DeltaAngle(restWorldYaw, CannonBallistics.YawTo(pivot != null ? pivot.position : transform.position, targetPoint));
            for (int c = 0; c < ElevationChoices.Length; c++)
            {
                float e = ElevationChoices[c];
                float y = bestYaw;
                for (int i = 0; i < 4; i++)
                {
                    ApplyAim(y, e);
                    y = Mathf.DeltaAngle(restWorldYaw, CannonBallistics.YawTo(MuzzlePosition, targetPoint));
                }
                ApplyAim(y, e);
                float speed = CannonBallistics.SpeedFor(MuzzlePosition, targetPoint, e);
                if (speed < 6f || speed > 40f) continue;
                targetYaw = y;
                targetElevation = e;
                muzzleSpeed = speed;
                solved = true;
                break;
            }
            ApplyAim(0f, 0f);
            yaw = 0f;
            elevation = 0f;
        }

        private void CaptureRest()
        {
            if (restCaptured) return;
            restCaptured = true;
            if (pivot != null) pivotRest = pivot.localRotation;
            if (barrel != null) barrelRest = barrel.localRotation;
            Vector3 fwd = pivot != null ? pivot.forward : transform.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.0001f)
            {
                fwd = transform.forward;
                fwd.y = 0f;
            }
            restWorldYaw = fwd.sqrMagnitude > 0.0001f ? Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg : 0f;
        }

        private void ApplyAim(float y, float e)
        {
            if (pivot != null) pivot.localRotation = pivotRest * Quaternion.Euler(0f, y, 0f);
            if (barrel != null) barrel.localRotation = barrelRest * Quaternion.Euler(-e, 0f, 0f);
        }

        private Vector3 ComputeTargetPoint()
        {
            if (seaWall == null) return transform.position + transform.forward * 10f;
            Renderer[] renderers = seaWall.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return seaWall.position + Vector3.up * 1.5f;
            Bounds b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
            return b.center;
        }

        private void BuildArc()
        {
            GameObject go = new GameObject("AimArc");
            go.layer = 2;
            go.transform.SetParent(transform, false);
            arc = go.AddComponent<LineRenderer>();
            arc.useWorldSpace = true;
            arc.positionCount = ArcPoints;
            arc.widthMultiplier = 0.09f;
            arc.numCapVertices = 2;
            arc.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            arc.receiveShadows = false;

            // Sprites/Default is in Always Included Shaders, so it survives WebGL shader stripping
            if (arcMaterial == null)
            {
                Shader shader = Shader.Find("Sprites/Default");
                if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
                if (shader != null) arcMaterial = new Material(shader) { name = "Cannon_AimArc" };
            }
            if (arcMaterial != null) arc.sharedMaterial = arcMaterial;
            arc.startColor = new Color(1f, 0.85f, 0.45f, 0.95f);
            arc.endColor = new Color(1f, 0.45f, 0.2f, 0.75f);
            arc.enabled = false;
        }

        private void UpdateArc()
        {
            if (arc == null || !arc.enabled) return;
            Vector3 start = MuzzlePosition;
            Vector3 velocity = CannonBallistics.LaunchDirection(restWorldYaw + yaw, elevation) * muzzleSpeed;
            if (!CannonBallistics.FlightTime(start, velocity, targetPoint.y, out float time)) time = 0.05f;
            for (int i = 0; i < ArcPoints; i++)
            {
                arcPoints[i] = CannonBallistics.PositionAt(start, velocity, time * i / (ArcPoints - 1));
            }
            arc.SetPositions(arcPoints);
        }

        #endregion

        #region Firing

        /// <summary>
        /// Fires the gun as laid: a sure miss when the aim is off (no roll), else an attack roll against the aim's
        /// DC. The ball flies, lands, and <paramref name="done"/> gets the result and the spotter's call.
        /// </summary>
        public void Fire(PlayerUnit pirate, Action<ShotResult, string> done)
        {
            if (firing || opened) return;
            Vector3 impact = PredictImpact();
            int dc = CannonBallistics.DcForAim(CannonBallistics.FlatDistance(impact, targetPoint));
            firing = true;
            if (dc == CannonBallistics.SureMiss)
            {
                Shoot(pirate, impact, ShotResult.SureMiss, CannonBallistics.MissCall(MuzzlePosition, targetPoint, impact), done);
                return;
            }
            ClassQuestRoll.Attack(pirate, "Fire the cannon", dc, AdvantageType.None, XpKey, result =>
            {
                if (result.isSuccess)
                {
                    Shoot(pirate, impact, ShotResult.Hit, null, done);
                    return;
                }
                // A near thing: the ball skips off the rocks a few metres off
                Vector3 away = impact - MuzzlePosition;
                away.y = 0f;
                away = away.sqrMagnitude > 0.01f ? away.normalized : Vector3.forward;
                Vector3 side = new Vector3(away.z, 0f, -away.x);
                Vector3 stray = impact + away * UnityEngine.Random.Range(-3f, 3f) + side * UnityEngine.Random.Range(-2.5f, 2.5f);
                if (CannonBallistics.FlatDistance(stray, targetPoint) < CannonBallistics.SpotOnRadius) stray += side * 2.5f;
                Shoot(pirate, stray, ShotResult.Miss, CannonBallistics.MissCall(MuzzlePosition, targetPoint, stray), done);
            });
        }

        private void Shoot(PlayerUnit pirate, Vector3 landing, ShotResult result, string call, Action<ShotResult, string> done)
        {
            if (pirate != null) pirate.TrySetAnimatorTrigger("Attack");
            if (Application.isPlaying && isActiveAndEnabled) StartCoroutine(Flight(landing, result, call, done));
            else Land(landing, result, call, done);
        }

        private IEnumerator Flight(Vector3 landing, ShotResult result, string call, Action<ShotResult, string> done)
        {
            Vector3 start = MuzzlePosition;
            if (SFXManager.Instance != null && !SFXManager.Instance.PlayNamed("Ability_pirate_blunderbuss_blast", start))
                SFXManager.Instance.PlaySFX(SFXClipType.SwordHit, start);
            AbilityVfx.PlayCameraShake(0.3f, 0.12f);

            Transform b = EnsureBall();
            float distance = CannonBallistics.FlatDistance(start, landing);
            float duration = Mathf.Clamp(distance / Mathf.Max(6f, muzzleSpeed * 0.9f), 0.5f, 1.8f);
            float apex = Mathf.Max(1f, distance * Mathf.Tan(Mathf.Max(5f, elevation) * Mathf.Deg2Rad) * 0.25f);
            if (b != null) b.gameObject.SetActive(true);
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                float k = t / duration;
                if (b != null) b.position = Vector3.Lerp(start, landing, k) + Vector3.up * (4f * apex * k * (1f - k));
                yield return null;
            }
            if (b != null) b.gameObject.SetActive(false);
            Land(landing, result, call, done);
        }

        private void Land(Vector3 landing, ShotResult result, string call, Action<ShotResult, string> done)
        {
            firing = false;
            float groundY = seaWall != null ? seaWall.position.y : landing.y;
            if (result == ShotResult.Hit)
            {
                if (Application.isPlaying) AbilityVfx.PlayExplosion(new Vector3(targetPoint.x, groundY, targetPoint.z));
                Breach();
            }
            else
            {
                if (Application.isPlaying) AbilityVfx.PlayExplosion(new Vector3(landing.x, groundY, landing.z));
                LockpickMinigameUI.ShowToast(result == ShotResult.SureMiss
                    ? call + "\nThe ball throws up a plume of spray. Re-lay the gun."
                    : call + " So close!\nThe ball skips off the rocks. Swab, load and try again.");
            }
            done?.Invoke(result, call);
        }

        private Transform EnsureBall()
        {
            if (ball != null) return ball;
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "Cannonball";
            go.layer = 2;
            Collider col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
            go.transform.SetParent(transform, true);
            go.transform.localScale = Vector3.one * 0.28f / Mathf.Max(0.01f, transform.lossyScale.x);
            Renderer barrelRenderer = barrel != null ? barrel.GetComponentInChildren<Renderer>() : null;
            if (barrelRenderer != null) go.GetComponent<Renderer>().sharedMaterial = barrelRenderer.sharedMaterial;
            go.SetActive(false);
            ball = go.transform;
            return ball;
        }

        /// <summary>The sea wall bursts: pieces fly apart, the cove opens.</summary>
        public void Breach()
        {
            if (opened) return;
            StoryFlags.Set(CoveOpenedFlag);
            ShowArc(false);
            LockpickMinigameUI.ShowToast("The sea wall bursts apart!\nPowderbeard's cove lies open.");
            if (Application.isPlaying)
            {
                AbilityVfx.PlayCameraShake(0.6f, 0.25f);
                SFXManager.Instance?.PlaySFX(SFXClipType.QuestComplete, targetPoint);
            }
            if (Application.isPlaying && isActiveAndEnabled) StartCoroutine(Shatter());
            else SetOpened();
        }

        private IEnumerator Shatter()
        {
            opened = true;
            isInteractable = false;
            SetBlockers(false);

            Vector3[] start = new Vector3[wallPieces.Length];
            Vector3[] scale = new Vector3[wallPieces.Length];
            Vector3[] dir = new Vector3[wallPieces.Length];
            Vector3 from = MuzzlePosition;
            for (int i = 0; i < wallPieces.Length; i++)
            {
                if (wallPieces[i] == null) continue;
                start[i] = wallPieces[i].position;
                scale[i] = wallPieces[i].localScale;
                Vector3 away = wallPieces[i].position - targetPoint + (targetPoint - from).normalized * 1.5f;
                away.y = 0f;
                dir[i] = (away.sqrMagnitude > 0.01f ? away.normalized : UnityEngine.Random.insideUnitSphere) * UnityEngine.Random.Range(2f, 4.5f);
            }

            const float duration = 0.8f;
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                float k = t / duration;
                for (int i = 0; i < wallPieces.Length; i++)
                {
                    if (wallPieces[i] == null) continue;
                    wallPieces[i].position = start[i] + dir[i] * k + Vector3.up * (Mathf.Sin(k * Mathf.PI) * 2f);
                    wallPieces[i].localScale = scale[i] * Mathf.Lerp(1f, 0.05f, k * k);
                    wallPieces[i].Rotate(new Vector3(280f, 150f, 90f) * Time.deltaTime, Space.Self);
                }
                yield return null;
            }
            SetOpened();
            if (Party.Leader != null) RuntimeNavMesh.RefreshAsync(Party.Leader.transform);
        }

        private void SetOpened()
        {
            opened = true;
            isInteractable = false;
            promptMessage = string.Empty;
            SetBlockers(false);
            for (int i = 0; i < wallPieces.Length; i++)
            {
                if (wallPieces[i] != null) wallPieces[i].gameObject.SetActive(false);
            }
            if (rewardChest != null) rewardChest.SetActive(true);
            if (arc != null) arc.enabled = false;
        }

        private void SetBlockers(bool on)
        {
            for (int i = 0; i < blockers.Length; i++)
            {
                if (blockers[i] != null) blockers[i].enabled = on;
            }
        }

        #endregion

        #region Chart

        /// <summary>Powderbeard's riddle, with this gun's numbers (the chart panel).</summary>
        public string BuildRiddle()
        {
            int elev = Mathf.RoundToInt(targetElevation);
            string lay;
            if (leaningPost != null)
            {
                int hands = Mathf.RoundToInt((targetYaw - BearingOf(leaningPost)) / HandDegrees);
                string side = hands >= 0 ? "starboard" : "larboard";
                int n = Mathf.Abs(hands);
                lay = n == 0
                    ? "Lay her dead on the leaning post"
                    : $"Lay her on the leaning post, then {NumberWord(n)} hand{(n == 1 ? "" : "s")} to {side}";
            }
            else
            {
                int deg = Mathf.RoundToInt(targetYaw);
                lay = $"Lay her {Mathf.Abs(deg)} degrees to {(deg >= 0 ? "starboard" : "larboard")} of her rest";
            }
            string raise = crowsNest != null && rock != null
                ? $"raise her till the crow's nest sits on the rock: {NumberWord(elev)} degrees on the quadrant, no more, no less."
                : $"raise her to {NumberWord(elev)} degrees on the quadrant, no more, no less.";

            return "Scrawled in a hand that shook from rum or fright:\n\n" +
                   "<i>\"The long nine on the bluff knows the way in.\n" +
                   lay + ",\n" +
                   "then " + raise + "\n" +
                   "Put one ball through the sea wall and the cove is yours.\"</i>\n\n" +
                   $"A note in the margin: a hand is {Mathf.RoundToInt(HandDegrees)} degrees on the bearing ring. Starboard is right.\n\n" +
                   "- P.";
        }

        private static readonly string[] Words =
        {
            "zero", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten",
            "eleven", "twelve", "thirteen", "fourteen", "fifteen", "sixteen", "seventeen", "eighteen", "nineteen", "twenty"
        };

        private static string NumberWord(int n)
        {
            if (n >= 0 && n < Words.Length) return Words[n];
            if (n > 20 && n < 100)
            {
                string[] tens = { "", "", "twenty", "thirty", "forty", "fifty", "sixty", "seventy", "eighty", "ninety" };
                return n % 10 == 0 ? tens[n / 10] : tens[n / 10] + "-" + Words[n % 10];
            }
            return n.ToString();
        }

        #endregion
    }
}
