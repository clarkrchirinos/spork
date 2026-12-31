using System.Collections.Generic;
using Spork.Cell;
using UnityEngine;

namespace Spork.Gameplay
{
    /// Parts dropped by killed creatures. A creature carrying a part the player hasn't unlocked yet drops one when it dies:
    /// the part floats where it died, turning slowly inside a pulsing gold aura. Swimming into it unlocks it in the editor.
    public class PartDrops : MonoBehaviour
    {
        /// Parts a creature can drop: the ones the player doesn't start with.
        public static readonly string[] Droppable = { "siphon", "cilia", "jet", "toxin", "spark", "spike" };
        /// How big the part shows (times the player's size), and how big its aura is.
        public const float PartSize = 1.6f, AuraSize = 4.4f;
        public static readonly Color Gold = new Color(1f, 0.84f, 0.25f, 0.95f);
        /// The bright middle of the aura, and how big it is compared with the aura.
        public static readonly Color GoldCore = new Color(1f, 0.96f, 0.62f, 0.9f);
        public const float CoreShare = 0.5f;

        public class Drop
        {
            public string partId;
            public Transform root, model, aura, core;
            public Renderer auraR, coreR;
            public float age;
        }

        public readonly List<Drop> items = new List<Drop>();
        CellStageGame game;

        public void Init(CellStageGame g) => game = g;

        /// A creature died: if it carried a part the player hasn't unlocked (and isn't already lying about), it drops one.
        public Drop FromCreature(CreatureCell c)
        {
            if (c == null || c.entry == null || c.entry.design == null) return null;
            var have = new List<string>();
            foreach (var p in c.entry.design.parts)
                if (System.Array.IndexOf(Droppable, p.id) >= 0 && !game.IsUnlocked(p.id) && !have.Contains(p.id) && !items.Exists(d => d.partId == p.id))
                    have.Add(p.id);
            if (have.Count == 0) return null;
            return Make(have[Random.Range(0, have.Count)], c.transform.position);
        }

        public Drop Make(string partId, Vector3 at)
        {
            var def = PartCatalog.Get(partId);
            if (def == null) return null;
            float s = game.player != null ? game.player.transform.localScale.x : 1f;
            var root = new GameObject("Dropped " + def.name).transform;
            root.SetParent(transform, false);
            at.y = 0f;
            root.position = at;

            // The gold aura: a soft glowing disc behind the part, facing the camera.
            var aura = new GameObject("gold aura").transform;
            aura.SetParent(root, false);
            aura.gameObject.AddComponent<MeshFilter>().sharedMesh = FoodSpawner.Quad;
            var ar = aura.gameObject.AddComponent<MeshRenderer>();
            ar.sharedMaterial = game.blobMaterial;
            ar.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ar.receiveShadows = false;
            var mpb = new MaterialPropertyBlock();
            mpb.SetFloat("_Softness", 1f);
            mpb.SetFloat("_Wobble", 0.15f);
            ar.SetPropertyBlock(mpb);
            aura.localScale = Vector3.one * AuraSize * s;
            // A smaller, brighter glow in its middle, so the aura shines.
            var core = new GameObject("gold core").transform;
            core.SetParent(root, false);
            core.localPosition = Vector3.up * 0.05f;
            core.gameObject.AddComponent<MeshFilter>().sharedMesh = FoodSpawner.Quad;
            var cr = core.gameObject.AddComponent<MeshRenderer>();
            cr.sharedMaterial = game.blobMaterial;
            cr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            cr.receiveShadows = false;
            cr.SetPropertyBlock(mpb);

            var model = PartFactory.Build(def, root).transform;
            model.localPosition = Vector3.up * 0.6f;
            model.localScale = Vector3.one * PartSize * s;

            var d = new Drop { partId = partId, root = root, model = model, aura = aura, auraR = ar, core = core, coreR = cr };
            items.Add(d);
            Show(d);
            return d;
        }

        void Show(Drop d)
        {
            float pulse = 1f + Mathf.Sin(d.age * 3f) * 0.12f;
            float s = game.player != null ? game.player.transform.localScale.x : 1f;
            d.aura.localScale = Vector3.one * AuraSize * s * pulse;
            var cam = game.cam != null ? game.cam.Cam : null;
            if (cam != null) d.aura.rotation = cam.transform.rotation;
            d.core.localScale = Vector3.one * AuraSize * CoreShare * s * (1f + Mathf.Sin(d.age * 3f + 0.8f) * 0.1f);
            if (cam != null) d.core.rotation = cam.transform.rotation;
            CellAssets.Tint(d.coreR, new Color(GoldCore.r, GoldCore.g, GoldCore.b, GoldCore.a * (0.85f + 0.15f * Mathf.Sin(d.age * 3f))));
            CellAssets.Tint(d.auraR, new Color(Gold.r, Gold.g, Gold.b, Gold.a * (0.75f + 0.25f * Mathf.Sin(d.age * 3f))));
            // The part turns slowly and bobs.
            d.model.localRotation = Quaternion.Euler(0f, d.age * 50f, 0f);
            d.model.localPosition = Vector3.up * (0.6f + Mathf.Sin(d.age * 2f) * 0.1f);
        }

        void Update()
        {
            if (game == null || game.mode != CellStageGame.Mode.Swimming) return;
            Step(Time.deltaTime);
        }

        /// Turns the drops and picks up any the player is touching.
        public void Step(float dt)
        {
            var player = game.player;
            for (int i = items.Count - 1; i >= 0; i--)
            {
                var d = items[i];
                d.age += dt;
                Show(d);
                if (player == null) continue;
                var gap = d.root.position - player.transform.position;
                gap.y = 0f;
                float reach = player.body.Radius * player.transform.localScale.x * 0.8f + 0.5f * player.transform.localScale.x;
                if (gap.magnitude > reach) continue;
                PickUp(d);
            }
        }

        void PickUp(Drop d)
        {
            items.Remove(d);
            CellAssets.Kill(d.root.gameObject);
            var def = PartCatalog.Get(d.partId);
            if (game.Unlock(d.partId) && game.hud != null)
                game.hud.Toast("You found a " + def.name + "! It's unlocked in the cell editor.");
        }

        /// Takes every drop away (a new level).
        public void Clear()
        {
            foreach (var d in items) if (d.root != null) CellAssets.Kill(d.root.gameObject);
            items.Clear();
        }
    }
}
