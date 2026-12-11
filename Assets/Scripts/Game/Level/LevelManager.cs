using System;
using System.Collections.Generic;
using UnityEngine;

namespace BearPi.TiltMaze
{
    /// <summary>
    /// Holds every board in the scene and exposes only the active mode's pack.
    /// Co-op boards (Coop=true) and solo boards (Coop=false) can live in the
    /// same scene; switching mode rebuilds this active list and selects level 0.
    /// </summary>
    public sealed class LevelManager : MonoBehaviour
    {
        [SerializeField] private LevelDefinition[] levels;
        [SerializeField] private BallController ball;
        [SerializeField] private bool coopMode = true;

        private readonly List<LevelDefinition> active = new();

        public event Action GoalReached;
        public event Action ModeChanged;

        public LevelDefinition Current => active.Count > 0 ? active[Index] : null;
        public BallController Ball => ball;
        public int Count => active.Count;
        public bool CoopMode => coopMode;
        public bool HasCoopLevels => HasAny(true);
        public bool HasSoloLevels => HasAny(false);
        public int Index { get; private set; }
        public bool HasNext => Index + 1 < active.Count;

        public string TitleAt(int index)
        {
            if (active.Count == 0) return string.Empty;
            return active[Mathf.Clamp(index, 0, active.Count - 1)].Title;
        }

        private void Awake()
        {
            // Build the active list early so the HUD can size its buttons, but
            // defer Select(0) until GameManager.Start has wired the ball and
            // mechanisms (legacy scenes load those during their own Awake).
            RebuildActive();
        }

        private bool HasAny(bool coop)
        {
            if (levels == null) return false;
            foreach (var level in levels)
                if (level != null && level.Coop == coop) return true;
            return false;
        }

        private void RebuildActive()
        {
            active.Clear();
            if (levels == null) return;
            foreach (var level in levels)
                if (level != null && level.Coop == coopMode) active.Add(level);

            // A scene without levels of the configured mode falls back to the
            // other pack instead of exposing an empty menu.
            if (active.Count == 0)
            {
                coopMode = !coopMode;
                foreach (var level in levels)
                    if (level != null && level.Coop == coopMode) active.Add(level);
            }
        }

        /// <summary>Switches between the co-op and solo packs.</summary>
        public bool SetMode(bool coop)
        {
            if (coop && !HasCoopLevels) return false;
            if (!coop && !HasSoloLevels) return false;
            if (coopMode == coop && active.Count > 0) return true;

            coopMode = coop;
            RebuildActive();
            if (active.Count == 0) return false;
            Select(0);
            ModeChanged?.Invoke();
            return true;
        }

        public void Select(int index)
        {
            if (active.Count == 0) return;
            if (Current != null) Current.Goal.Reached -= OnGoal;
            Index = Mathf.Clamp(index, 0, active.Count - 1);
            for (int i = 0; i < levels.Length; i++)
                levels[i].gameObject.SetActive(levels[i] == Current);

            Current.Goal.Reached += OnGoal;
            ResetBall();
        }

        public void ResetBall()
        {
            if (Current == null) return;
            Current.Tilt.AcceptingTilt = false;
            Current.Tilt.ResetTilt();
            if (ball != null) ball.ResetAt(Current.SpawnPosition);
            Current.Mechanisms?.ResetMechanisms();
            Current.Gadgets?.ResetGadgets();
        }

        private void OnGoal(BallController reached)
        {
            if (reached == ball) GoalReached?.Invoke();
        }

        private void OnDestroy()
        {
            if (Current != null) Current.Goal.Reached -= OnGoal;
            ModeChanged = null;
        }
    }
}
