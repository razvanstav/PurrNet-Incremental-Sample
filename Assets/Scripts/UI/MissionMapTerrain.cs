using UnityEngine;
using UnityEngine.UI;

namespace ProgressiveSample
{
    // Chart marks are sampled from the actual streamed trees and ore, in the same XZ projection as the pins.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class MissionMapTerrain : MaskableGraphic
    {
        private BaseMineable[] _nodes;
        private Vector2 _center, _player, _target;
        private Vector2? _linked;
        private float _metersPerUnit;
        private bool _visible;
        private readonly bool[] _occupied = new bool[48 * 28];

        protected override void Awake()
        {
            base.Awake();
            raycastTarget = false;
        }

        internal void Survey()
        {
            _nodes = Object.FindObjectsByType<BaseMineable>();
            SetVerticesDirty();
        }

        internal void Place(Vector2 center, float metersPerUnit, bool visible, Vector2 player, Vector2 target, Vector2? linked)
        {
            visible &= metersPerUnit < 3f;
            if (center == _center && Mathf.Approximately(metersPerUnit, _metersPerUnit) &&
                _visible == visible && _player == player && _target == target && _linked == linked) return;
            _center = center;
            _metersPerUnit = metersPerUnit;
            _player = player;
            _target = target;
            _linked = linked;
            _visible = visible;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (!_visible || _nodes == null || _metersPerUnit <= 0f) return;
            var rect = rectTransform.rect;
            System.Array.Clear(_occupied, 0, _occupied.Length);
            foreach (var node in _nodes)
            {
                if (!node || !node.gameObject.activeInHierarchy || node.currentHealth <= 0) continue;
                var world = node.transform.position;
                Vector2 pos = (new Vector2(world.x, world.z) - _center) / _metersPerUnit;
                if (pos.x <= rect.xMin + 8 || pos.x >= rect.xMax - 8 || pos.y <= rect.yMin + 9 || pos.y >= rect.yMax - 9 ||
                    (pos - _player).sqrMagnitude < 250 || (pos - _target).sqrMagnitude < 250 ||
                    (_linked.HasValue && (pos - _linked.Value).sqrMagnitude < 250)) continue;
                int column = Mathf.Clamp((int)((pos.x - rect.xMin) / rect.width * 48), 0, 47);
                int row = Mathf.Clamp((int)((pos.y - rect.yMin) / rect.height * 28), 0, 27);
                int cell = row * 48 + column;
                if (_occupied[cell]) continue;
                _occupied[cell] = true;
                if (node.resourceType == ResourceType.Wood)
                {
                    var tint = new Color32(47, 79, 57, 178);
                    Triangle(mesh, pos + new Vector2(0, 4), pos + new Vector2(-3, -1), pos + new Vector2(3, -1), tint);
                    Triangle(mesh, pos + new Vector2(0, 1), pos + new Vector2(-4, -4), pos + new Vector2(4, -4), tint);
                }
                else
                {
                    var tint = new Color32(207, 194, 159, 110);
                    Triangle(mesh, pos + new Vector2(-4, -2), pos + new Vector2(-1, 3), pos + new Vector2(4, -2), tint);
                }
            }
        }

        private static void Triangle(VertexHelper mesh, Vector2 a, Vector2 b, Vector2 c, Color32 color)
        {
            int first = mesh.currentVertCount;
            mesh.AddVert(a, color, Vector2.zero);
            mesh.AddVert(b, color, Vector2.zero);
            mesh.AddVert(c, color, Vector2.zero);
            mesh.AddTriangle(first, first + 1, first + 2);
        }
    }
}
