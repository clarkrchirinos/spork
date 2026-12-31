using System;
using Spork.Cell;
using Spork.Creature;
using Spork.CreatureStage;
using UnityEngine;
using static Spork.TribeStage.StrangerHuts;

namespace Spork.TribeStage
{
    /// The feast ground: a fire pit with a spit over it and low tables round it, inside a ring of painted poles that lean in,
    /// with strings of little cloths from one to the next. And what is laid out there for a feast.
    public static class FeastGround
    {
        /// The whole ground; what is in the way in the middle; where the guests sit, and yours behind them.
        public const float Radius = 4.8f, Solid = 2.1f, GuestRing = 3.3f, HostRing = 5.4f;
        /// How far from the village's fire it has to be: past everybody's places.
        public const float FromFire = Village.FireRing * 0.75f + 3f + Radius + 0.7f;
        const int Poles = 7, Tables = 5;
        static readonly Color Slab = new Color(0.78f, 0.58f, 0.38f), Bowl = new Color(0.62f, 0.42f, 0.26f);

        static Vector3 Pole(int i, float up)
        {
            float a = (i + 0.5f) * Whole / Poles;
            return Round(a, Mathf.Lerp(Radius, Radius - 0.9f, up * up), up * 3.1f);
        }

        static Vector3 Table(int i, float y) => Round((i + 0.5f) * Whole / Tables, 1.62f, y);

        public static void Model(Transform root, Color colour)
        {
            void Piece(string name, Color c, Action<MeshKit.Builder> build) => Village.Piece(root, name, MeshKit.Cached("feast ground " + name, build), CellAssets.part, c);
            Piece("stones", Island.RockColor, b =>
            {
                for (int i = 0; i < 10; i++) MeshKit.Sphere(b, MeshKit.TRS(Round(i * Whole / 10f, 0.98f, 0.1f), new Vector3(0f, i * 53f, 0f), new Vector3(0.3f, 0.24f, 0.25f)), 9, 6, 0.1f, i + 2);
                for (int i = 0; i < 34; i++) MeshKit.Sphere(b, MeshKit.TRS(Round(i * Whole / 34f, Radius - 0.15f, 0.03f), new Vector3(0f, i * 71f, 0f), new Vector3(0.24f, 0.15f, 0.2f) * (1f + 0.25f * Mathf.Sin(i * 2.7f))), 7, 5, 0.12f, i);
            });
            Piece("ashes", new Color(0.2f, 0.17f, 0.18f), b => MeshKit.Sphere(b, MeshKit.TRS(new Vector3(0f, 0.02f, 0f), Vector3.zero, new Vector3(0.9f, 0.1f, 0.9f)), 14, 5, 0.08f, 5));
            Piece("logs", Log, b => { for (int i = 0; i < 5; i++) { float a = i * Whole / 5f; Stick(b, Round(a, 0.75f, 0.08f), Round(a, 0.05f, 0.5f), 0.11f, 0.08f); } });
            Piece("spit", Island.Bark, b =>
            {
                foreach (float s in new[] { -1f, 1f }) foreach (float t in new[] { -1f, 1f }) Stick(b, new Vector3(s * 1.2f, 0f, t * 0.22f), new Vector3(s * 1.2f, 1.45f, -t * 0.08f), 0.06f, 0.045f);
                Stick(b, new Vector3(-1.4f, 1.34f, 0f), new Vector3(1.4f, 1.34f, 0f), 0.045f, 0.045f);
            });
            // Slices of a thick trunk to eat from.
            Piece("wood", Island.Bark, b => { for (int i = 0; i < Tables; i++) MeshKit.Cone(b, MeshKit.TRS(Table(i, 0f), new Vector3(-90f, 0f, 0f), Vector3.one), 14, 0.42f, 0.3f, 0.45f); });
            Piece("cut ends", Slab, b => { for (int i = 0; i < Tables; i++) MeshKit.Cone(b, MeshKit.TRS(Table(i, 0.29f), new Vector3(-90f, 0f, 0f), Vector3.one), 14, 0.42f, 0.03f, 0.4f); });
            Piece("poles", Island.Bark, b => { for (int i = 0; i < Poles; i++) { int k = i; Bent(b, 8, 0.1f, t => Pole(k, t) + Vector3.down * (0.3f * (1f - t))); } });
            Piece("bands", colour, b =>
            {
                for (int i = 0; i < Poles; i++) foreach (float up in new[] { 0.3f, 0.6f, 0.9f }) Stick(b, Pole(i, up - 0.045f), Pole(i, up + 0.045f), 0.135f, 0.135f);
            });
            Vector3 String(int i, float t) => Vector3.Lerp(Pole(i, 0.97f), Pole((i + 1) % Poles, 0.97f), t) + Vector3.down * (0.45f * Mathf.Sin(t * Mathf.PI));
            Piece("cord", Thatch, b => { for (int i = 0; i < Poles; i++) { int k = i; Bent(b, 8, 0.022f, t => String(k, t)); } });
            // Little cloths, every other one in the tribe's colour.
            void Cloths(MeshKit.Builder b, int which)
            {
                for (int i = 0; i < Poles; i++)
                    for (int j = which; j < 7; j += 2)
                    {
                        float t = (j + 1f) / 8f;
                        Vector3 at = String(i, t), along = (String(i, t + 0.02f) - String(i, t - 0.02f)).normalized;
                        Sheet(b, 2, 2, (u, v) => at + along * ((u - 0.5f) * 0.42f * (1f - v)) + Vector3.down * (v * 0.5f));
                    }
            }
            Piece("cloth", colour, b => Cloths(b, 0));
            Piece("hides", Hide, b => Cloths(b, 1));
        }

        /// The food on the tables, and the roast over the fire.
        public static Transform Food(Transform ground)
        {
            var root = new GameObject("food").transform;
            root.SetParent(ground, false);
            var goods = new[] { Good.Fruit, Good.Meat, Good.Fish, Good.Fruit, Good.Meat };
            for (int i = 0; i < Tables; i++)
            {
                var t = new GameObject("table").transform;
                t.SetParent(root, false);
                t.localPosition = Table(i, 0.32f);
                t.localRotation = Quaternion.Euler(0f, i * 50f, 0f);
                t.localScale = Vector3.one * 0.62f;
                var good = TribeDiet.Kind(goods[i]);
                Village.Piece(t, "heap", JobWear.GoodMesh(good, 3), CellAssets.part, JobWear.GoodColor(good));
            }
            if (!TribeDiet.Meat) Village.Piece(root, "baked fruit", MeshKit.Cached("feast baked fruit", b => { for (int i = -1; i <= 1; i++) MeshKit.Sphere(b, MeshKit.TRS(new Vector3(i * 0.5f, 1.34f, 0f), Vector3.zero, new Vector3(0.24f, 0.27f, 0.27f)), 12, 8); }), CellAssets.part, WorkHuts.Baked);
            else Village.Piece(root, "roast", MeshKit.Cached("feast roast", b => MeshKit.Sphere(b, MeshKit.TRS(new Vector3(0f, 1.34f, 0f), Vector3.zero, new Vector3(0.62f, 0.3f, 0.32f)), 12, 8, 0.06f, 4)), CellAssets.part, new Color(0.62f, 0.25f, 0.18f));
            return root;
        }

        /// A guest's own bowl. What is in it is the piece called "helping".
        public static Transform BowlAt(Transform parent, Vector3 at)
        {
            var root = new GameObject("bowl").transform;
            root.SetParent(parent, true);
            root.position = at;
            Village.Piece(root, "wood", MeshKit.Cached("feast bowl", b => MeshKit.Cone(b, MeshKit.TRS(Vector3.zero, new Vector3(-90f, 0f, 0f), Vector3.one), 12, 0.16f, 0.16f, 0.29f)), CellAssets.part, Bowl);
            Village.Piece(root, "helping", MeshKit.Cached("feast helping", b =>
            {
                for (int i = 0; i < 7; i++) { float a = i * Whole / 6f, r = i == 6 ? 0f : 0.15f; MeshKit.Sphere(b, MeshKit.TRS(Round(a, r, i == 6 ? 0.29f : 0.2f), Vector3.zero, Vector3.one * 0.1f), 7, 5); }
            }), CellAssets.part, JobWear.GoodColor(Good.Food));
            return root;
        }
    }
}
