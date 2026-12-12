using System.Collections.Generic;
using LabApi.Features.Wrappers;
using UnityEngine;
using PrimitiveFlags = AdminToys.PrimitiveFlags;
using Logger = LabApi.Features.Console.Logger;

namespace Scp049Skin
{
    public sealed class Rig
    {
        private readonly List<AdminToy> owned = new List<AdminToy>();
        // Keep the synchronized transform near the face. A rotation update should
        // not swing the brim in an arc around the player's feet.
        private static readonly Vector3 HeadPivot = new Vector3(0f, Shell.EyeY, -0.025f);
        private const int HeadBone = 6;
        private readonly List<AdminToy> eyeParts = new List<AdminToy>(4);
        private readonly List<Piece> eyes = new List<Piece>(2);
        private Transform headBone;
        private Transform headModel;
        private Matrix4x4 bindPose;
        private float nextBind;
        private float invalidTime;
        private readonly Dictionary<string, Color> tints = BuildTints();
        private PrimitiveObjectToy root;
        private PrimitiveObjectToy head;
        private List<AdminToy> hatParts = new List<AdminToy>();
        private readonly CapeMotion motion = new CapeMotion();
        private readonly Dictionary<Slot, PrimitiveObjectToy> cloth = new Dictionary<Slot, PrimitiveObjectToy>(5);
        private Vector3 previous;

        public Rig(Player player, HatStyle hat)
        {
            Player = player;
            previous = player.Position;
            Build(hat);
        }

        public Player Player { get; private set; }
        public HatStyle Hat { get; private set; }

        public void Rebuild(HatStyle hat)
        {
            if (hat == Hat) return;
            if (eyeParts.Count != 0) ReplaceHat(hat);
            Hat = hat;
        }

        private void ReplaceHat(HatStyle hat)
        {
            var pieces = new List<Piece>(20);
            Shell.AddHat(pieces, hat);
            var replacement = new List<AdminToy>(pieces.Count);
            try
            {
                foreach (Piece piece in pieces)
                    SpawnPiece(piece, head.Transform, HeadPivot, replacement);
            }
            catch
            {
                RemoveParts(replacement);
                throw;
            }
            RemoveParts(hatParts);
            hatParts = replacement;
        }

        public void Tick(float dt)
        {
            if (root == null || Player == null || Player.GameObject == null) return;
            Vector3 position = Player.Position;
            Vector3 flat = position - previous;
            flat.y = 0f;
            previous = position;
            motion.Advance(dt, flat.magnitude, Vector3.Dot(flat, root.Transform.right));
            foreach (var pair in cloth)
            {
                float pitch, roll;
                motion.Pose(pair.Key, out pitch, out roll);
                pair.Value.Transform.localRotation = Quaternion.Euler(pitch, 0f, roll);
            }
            UpdateHead(dt);
        }

        private static Vector3 Pivot(Slot slot)
        {
            float y, z;
            Shell.ClothPivot(slot, out y, out z);
            return new Vector3(0f, y, z);
        }

        private void AddClothGroup(Slot slot)
        {
            Slot parent = Shell.ClothParent(slot);
            var group = Group(parent == Slot.Body ? root.Transform : cloth[parent].Transform,
                Pivot(slot) - Pivot(parent), false);
            group.SyncInterval = 1f / 30f;
            cloth.Add(slot, group);
        }

        public void Destroy()
        {
            Clear();
        }

        private void Build(HatStyle requested)
        {
            root = Group(Player.GameObject.transform, new Vector3(0f, Shell.ModelOffsetY, 0f), true);
            AddClothGroup(Slot.Cape);
            AddClothGroup(Slot.HemLeft);
            AddClothGroup(Slot.HemRight);
            AddClothGroup(Slot.TailLeft);
            AddClothGroup(Slot.TailRight);
            Hat = requested;
            head = Group(root.Transform, HeadPivot, false);
            head.SyncInterval = 0.025f;
            Piece[] pieces = Shell.Build(HatStyle.Hood);
            for (int i = 0; i < pieces.Length; i++)
            {
                Piece piece = pieces[i];
                Transform parent = root.Transform;
                Vector3 pivot = Vector3.zero;
                PrimitiveObjectToy group;
                if (cloth.TryGetValue(piece.Slot, out group))
                {
                    parent = group.Transform;
                    pivot = Pivot(piece.Slot);
                }
                else if (piece.Slot == Slot.Eyes)
                {
                    eyes.Add(piece);
                    continue;
                }
                SpawnPiece(piece, parent, pivot, owned);
            }
            AddLight(root.Transform, new Vector3(0f, Shell.PendantY + 0.01f, Shell.PendantZ + 0.055f),
                new Color(1f, 0.91f, 0.72f), 0.52f, 0.44f, owned);
            UpdateHead(0f);
            Logger.Info("049 skin on " + Player.Nickname + ": " + Hat + ", " + (owned.Count + hatParts.Count + eyeParts.Count) + " parts");
        }

        private void SpawnPiece(Piece piece, Transform parent, Vector3 pivot, List<AdminToy> destination)
        {
            Vector3 local = new Vector3(piece.X, piece.Y, piece.Z) - pivot;
            float height = piece.Cylinder ? piece.SY * 0.5f : piece.SY;
            PrimitiveObjectToy toy = PrimitiveObjectToy.Create(local, Quaternion.Euler(piece.Pitch, piece.Yaw, piece.Roll), new Vector3(piece.SX, height, piece.SZ), parent, false);
            destination.Add(toy);
            toy.Type = piece.Cylinder ? PrimitiveType.Cylinder : piece.Sphere ? PrimitiveType.Sphere : PrimitiveType.Cube;
            toy.Flags = PrimitiveFlags.Visible;
            Color color;
            toy.Color = tints.TryGetValue(piece.Tint, out color) ? color : Color.white;
            toy.IsStatic = true;
            toy.Spawn();
        }

        private void AddLight(Transform parent, Vector3 localPosition, Color tint, float range, float intensity, List<AdminToy> destination)
        {
            LightSourceToy light = LightSourceToy.Create(localPosition, parent, false);
            destination.Add(light);
            light.Type = LightType.Point;
            light.Color = tint;
            light.Range = range;
            light.Intensity = intensity;
            light.ShadowType = LightShadows.None;
            light.IsStatic = true;
            light.Spawn();
        }

        private bool TryBindHead()
        {
            var model = Player.GameObject.GetComponentInChildren<PlayerRoles.FirstPersonControl.Thirdperson.CharacterModel>(true);
            if (model == null) return false;
            foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (skin.sharedMesh == null) continue;
                Transform[] bones = skin.bones;
                if (bones == null || bones.Length <= HeadBone || bones[HeadBone] == null) continue;
                Matrix4x4[] poses = skin.sharedMesh.bindposes;
                if (poses == null || poses.Length <= HeadBone) continue;
                headBone = bones[HeadBone];
                headModel = skin.transform;
                bindPose = poses[HeadBone];
                return true;
            }
            return false;
        }

        private bool AlignHead(float dt)
        {
            if (headModel == null || headBone == null)
            {
                nextBind -= dt;
                if (nextBind > 0f) return false;
                nextBind = 0.2f;
                if (!TryBindHead()) return false;
            }

            Transform anchor = root.Transform;
            Matrix4x4 posed = anchor.worldToLocalMatrix * headBone.localToWorldMatrix * bindPose
                * headModel.worldToLocalMatrix * anchor.localToWorldMatrix;
            Vector3 position = posed.MultiplyPoint3x4(HeadPivot);
            Vector3 forward = posed.MultiplyVector(Vector3.forward);
            Vector3 up = posed.MultiplyVector(Vector3.up);
            if (!((position - HeadPivot).sqrMagnitude < 0.09f) ||
                !(Vector3.Cross(forward, up).sqrMagnitude > 0.0001f)) return false;

            head.Transform.localPosition = position;
            head.Transform.localRotation = Quaternion.LookRotation(forward, up);
            return true;
        }

        private void UpdateHead(float dt)
        {
            if (!AlignHead(dt))
            {
                // Allow a transient animation update to settle. A missing pose
                // must never leave visible accessories stuck to the torso.
                invalidTime += dt;
                if (invalidTime > 0.10f)
                {
                    RemoveParts(hatParts);
                    RemoveParts(eyeParts);
                    headModel = null;
                    headBone = null;
                }
                return;
            }
            invalidTime = 0f;
            if (eyeParts.Count != 0) return;
            try
            {
                var eyeTint = new Color(0.94f, 0.66f, 0.39f);
                foreach (Piece eye in eyes)
                {
                    SpawnPiece(eye, head.Transform, HeadPivot, eyeParts);
                    AddLight(head.Transform, new Vector3(eye.X, eye.Y, 0.050f) - HeadPivot,
                        eyeTint, 0.12f, 0.065f, eyeParts);
                }
                ReplaceHat(Hat);
            }
            catch
            {
                RemoveParts(eyeParts);
                throw;
            }
        }

        private PrimitiveObjectToy Group(Transform parent, Vector3 at, bool isStatic)
        {
            PrimitiveObjectToy toy = PrimitiveObjectToy.Create(at, Quaternion.identity, Vector3.one, parent, false);
            owned.Add(toy);
            toy.Flags = PrimitiveFlags.None;
            toy.IsStatic = isStatic;
            toy.SyncInterval = 0.05f;
            toy.MovementSmoothing = 0;
            toy.Spawn();
            return toy;
        }

        private static void RemoveParts(List<AdminToy> parts)
        {
            for (int i = parts.Count - 1; i >= 0; i--)
                if (!parts[i].IsDestroyed) parts[i].Destroy();
            parts.Clear();
        }

        private void Clear()
        {
            RemoveParts(hatParts);
            RemoveParts(eyeParts);
            RemoveParts(owned);
            head = null;
            headModel = null;
            headBone = null;
            root = null;
            cloth.Clear();
        }

        private static Dictionary<string, Color> BuildTints()
        {
            var map = new Dictionary<string, Color>();
            map.Add("cape", new Color(0.098f, 0.126f, 0.152f));
            map.Add("cape-fold", new Color(0.134f, 0.164f, 0.191f));
            map.Add("cape-seam", new Color(0.183f, 0.215f, 0.239f));
            map.Add("hat-felt", new Color(0.126f, 0.137f, 0.155f));
            map.Add("hat-leather", new Color(0.204f, 0.129f, 0.094f));
            map.Add("hat-stitch", new Color(0.325f, 0.226f, 0.157f));
            map.Add("felt", new Color(0.102f, 0.109f, 0.127f));
            map.Add("felt-edge", new Color(0.048f, 0.051f, 0.058f));
            map.Add("hatband", new Color(0.205f, 0.151f, 0.125f));
            map.Add("binding", new Color(0.144f, 0.168f, 0.190f));
            map.Add("lapel", new Color(0.203f, 0.226f, 0.234f));
            map.Add("cloth-edge", new Color(0.309f, 0.316f, 0.305f));
            map.Add("robe", new Color(0.157f, 0.166f, 0.172f));
            map.Add("clasp", new Color(0.35f, 0.31f, 0.27f));
            map.Add("metal", new Color(0.45f, 0.50f, 0.52f));
            map.Add("cross-glow", new Color(1f, 0.94f, 0.76f));
            map.Add("eye-glint", new Color(0.82f, 0.60f, 0.35f));
            map.Add("leather", new Color(0.233f, 0.142f, 0.094f));
            map.Add("leather-edge", new Color(0.365f, 0.238f, 0.160f));
            map.Add("brass", new Color(0.51f, 0.395f, 0.245f));
            map.Add("amber", new Color(0.455f, 0.257f, 0.105f));
            map.Add("green-glass", new Color(0.228f, 0.393f, 0.333f));
            map.Add("paper", new Color(0.65f, 0.587f, 0.449f));
            map.Add("cape-ridge", new Color(0.161f, 0.186f, 0.205f));
            map.Add("enamel", new Color(0.085f, 0.181f, 0.176f));
            map.Add("gold-edge", new Color(0.687f, 0.537f, 0.331f));
            map.Add("leather-shadow", new Color(0.095f, 0.058f, 0.043f));
            map.Add("honey", new Color(0.733f, 0.492f, 0.233f));
            map.Add("sea-glass", new Color(0.484f, 0.647f, 0.565f));
            map.Add("piping", new Color(0.268f, 0.275f, 0.274f));
            map.Add("coat-shadow", new Color(0.143f, 0.150f, 0.157f));
            map.Add("cape-shadow", new Color(0.074f, 0.089f, 0.105f));
            map.Add("lining", new Color(0.227f, 0.099f, 0.105f));
            return map;
        }
    }
}
