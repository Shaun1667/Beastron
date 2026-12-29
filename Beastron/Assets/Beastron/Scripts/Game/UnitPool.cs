using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Beastron.Game
{
    /// <summary>
    /// Takes the waits out of a running match. The first time a model is drawn the game stands still for more than half a second, and so it does for a quarter of a second
    /// whenever a unit with cloth is made, because its cloth has to be worked out anew. So <see cref="Warm"/> draws every card once before the match begins, and units with
    /// cloth are kept when they fall and used again: a cloth that is only switched off and on is not worked out a second time.
    /// </summary>
    public class UnitPool
    {
        readonly Dictionary<CardData, Stack<GameObject>> resting = new Dictionary<CardData, Stack<GameObject>>();

        /// <summary>Units of this card are kept and used again.</summary>
        public bool Keeps(CardData card) => resting.ContainsKey(card);

        /// <summary>Makes and draws every card behind a covered screen, one after the other; of those with cloth, enough for two plays stay ready.</summary>
        /// <param name="at">Where the cameras see them.</param>
        public IEnumerator Warm(IEnumerable<CardData> cards, Vector3 at, System.Action<float> progress)
        {
            var jobs = new List<(CardData card, bool keep)>();
            foreach (var c in cards.Where(c => c != null && c.prefab != null).Distinct())
            {
                bool cloth = c.type == CardType.Unit && c.prefab.GetComponentInChildren<Cloth>(true) != null;
                if (cloth) resting[c] = new Stack<GameObject>();
                for (int i = 0; i < (cloth ? Mathf.Max(1, c.count) * 2 : 1); i++) jobs.Add((c, cloth));
            }
            for (int i = 0; i < jobs.Count; i++)
            {
                var go = Object.Instantiate(jobs[i].card.prefab, at, Quaternion.identity); DropTests(go);
                for (int f = 0; f < 4; f++) yield return null;      // the work is done in the second or third frame
                if (jobs[i].keep) { go.SetActive(false); resting[jobs[i].card].Push(go); } else Object.Destroy(go);
                progress?.Invoke((i + 1f) / jobs.Count);
            }
        }

        /// <summary>A model for this card, standing there: a rested one if there is one, else a new one.</summary>
        public GameObject Take(CardData card, Vector3 at, Quaternion facing)
        {
            if (resting.TryGetValue(card, out var ready))
                while (ready.Count > 0)
                {
                    var go = ready.Pop(); if (go == null) continue;
                    var cloths = go.GetComponentsInChildren<Cloth>(true);
                    if (cloths.Any(c => Broken(c))) { Object.Destroy(go); continue; }      // a cloth that has flown apart stays that way
                    go.transform.SetPositionAndRotation(at, facing); go.SetActive(true);
                    foreach (var c in cloths) c.ClearTransformMotion();
                    return go;
                }
            return Object.Instantiate(card.prefab, at, facing);
        }

        /// <summary>Takes a fallen unit off the field and makes a plain model of it again.</summary>
        public void Return(GameObject go, CardData card)
        {
            foreach (var c in new Component[] { go.GetComponent<UnitBrain>(), go.GetComponent<UnitView>(), go.GetComponent<FlameStream>(), go.GetComponent<Entity>() }) if (c != null) Object.DestroyImmediate(c);
            foreach (string made in new[] { "Aim", "Flame" }) { var t = go.transform.Find(made); if (t != null) Object.DestroyImmediate(t.gameObject); }
            go.SetActive(false); resting[card].Push(go);
        }

        static bool Broken(Cloth cloth) { foreach (var v in cloth.vertices) if (float.IsNaN(v.x + v.y + v.z)) return true; return false; }

        /// <summary>The rig tests' drivers are not part of a unit in play.</summary>
        public static void DropTests(GameObject go)
        {
            foreach (var d in go.GetComponents<Beastron.Dev.MachineDemo>()) Object.Destroy(d);
            foreach (var d in go.GetComponents<Beastron.Dev.RigTestMotion>()) Object.Destroy(d);
        }
    }
}
