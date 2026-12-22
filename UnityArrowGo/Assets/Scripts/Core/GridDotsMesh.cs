using System.Collections.Generic;
using UnityEngine;

namespace ArrowGo.Core
{
    /// <summary>
    /// Renders all subtle background grid dots in a single static Mesh (1 draw call per board).
    /// Supports the original 0.65s center-out disappearing ripple wave on level completion!
    /// </summary>
    public sealed class GridDotsMesh : MonoBehaviour
    {
        private MeshFilter _meshFilter;
        private MeshRenderer _meshRenderer;
        private Mesh _mesh;

        private readonly List<Vector3> _verts = new List<Vector3>(2048);
        private readonly List<Vector2> _uvs = new List<Vector2>(2048);
        private readonly List<Color32> _colors = new List<Color32>(2048);
        private readonly List<int> _tris = new List<int>(4096);
        private readonly List<float> _dotDistNorm = new List<float>(700);
        private readonly List<Vector2> _dotCenters = new List<Vector2>(700);

        private Color32 _baseColor;
        private float _baseRadius;
        private bool _waveActive;
        private float _waveElapsed;
        private const float WaveDuration = 0.65f;

        public void EnsureInitialized(Material dotMaterial)
        {
            if (_meshFilter != null) return;
            _meshFilter = gameObject.AddComponent<MeshFilter>();
            _meshRenderer = gameObject.AddComponent<MeshRenderer>();
            _meshRenderer.sharedMaterial = dotMaterial;
            _meshRenderer.sortingOrder = 0;
            _meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _meshRenderer.receiveShadows = false;
            _meshRenderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;

            _mesh = new Mesh { name = "GridDotsMesh" };
            _mesh.MarkDynamic();
            _meshFilter.sharedMesh = _mesh;
        }

        public void Rebuild(int rows, int cols, float cellSize, Color dotColor)
        {
            _verts.Clear();
            _uvs.Clear();
            _colors.Clear();
            _tris.Clear();
            _dotDistNorm.Clear();
            _dotCenters.Clear();

            _waveActive = false;
            _waveElapsed = 0f;
            _baseRadius = Mathf.Clamp(cellSize * 0.062f, 1.8f, 3.0f);
            _baseColor = dotColor;

            float maxDist = Mathf.Max(1f, Mathf.Sqrt(rows * rows + cols * cols) * cellSize * 0.5f);

            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    Vector2 p = SnakeGeometry2D.GridToWorld(r, c, rows, cols, cellSize);
                    _dotCenters.Add(p);
                    _dotDistNorm.Add(Mathf.Clamp01(p.magnitude / maxDist));

                    int idx = _verts.Count;
                    _verts.Add(new Vector3(p.x - _baseRadius, p.y - _baseRadius, 0f));
                    _verts.Add(new Vector3(p.x + _baseRadius, p.y - _baseRadius, 0f));
                    _verts.Add(new Vector3(p.x + _baseRadius, p.y + _baseRadius, 0f));
                    _verts.Add(new Vector3(p.x - _baseRadius, p.y + _baseRadius, 0f));

                    _uvs.Add(new Vector2(-1f, -1f));
                    _uvs.Add(new Vector2(1f, -1f));
                    _uvs.Add(new Vector2(1f, 1f));
                    _uvs.Add(new Vector2(-1f, 1f));

                    _colors.Add(_baseColor);
                    _colors.Add(_baseColor);
                    _colors.Add(_baseColor);
                    _colors.Add(_baseColor);

                    _tris.Add(idx);     _tris.Add(idx + 2); _tris.Add(idx + 1);
                    _tris.Add(idx);     _tris.Add(idx + 3); _tris.Add(idx + 2);
                }
            }

            _mesh.Clear(false);
            _mesh.SetVertices(_verts);
            _mesh.SetUVs(0, _uvs);
            _mesh.SetColors(_colors);
            _mesh.SetTriangles(_tris, 0, true);
        }

        public void TriggerVictoryWave()
        {
            _waveActive = true;
            _waveElapsed = 0f;
        }

        public void StepVictoryWave(float dt)
        {
            if (!_waveActive || _dotCenters.Count == 0) return;
            _waveElapsed += dt;
            float normT = _waveElapsed / WaveDuration;

            Color32 pulseBlue = GameConstants.Hex32("#3B82F6");

            for (int i = 0; i < _dotCenters.Count; i++)
            {
                float d = _dotDistNorm[i] * 0.65f;
                float local = Mathf.Clamp01((normT - d) / 0.35f);

                float scale;
                Color32 c;
                if (local <= 0f)
                {
                    scale = 1f;
                    c = _baseColor;
                }
                else if (local < 0.32f)
                {
                    float u = local / 0.32f;
                    scale = Mathf.Lerp(1f, 1.85f, u);
                    c = Color32.Lerp(_baseColor, pulseBlue, u);
                    c.a = (byte)Mathf.RoundToInt(Mathf.Lerp(_baseColor.a, 240f, u));
                }
                else
                {
                    float u = (local - 0.32f) / 0.68f;
                    scale = Mathf.Lerp(1.85f, 0f, u);
                    c = pulseBlue;
                    c.a = (byte)Mathf.RoundToInt(240f * (1f - u));
                }

                Vector2 p = _dotCenters[i];
                float rad = _baseRadius * scale;
                int v = i * 4;
                _verts[v]     = new Vector3(p.x - rad, p.y - rad, 0f);
                _verts[v + 1] = new Vector3(p.x + rad, p.y - rad, 0f);
                _verts[v + 2] = new Vector3(p.x + rad, p.y + rad, 0f);
                _verts[v + 3] = new Vector3(p.x - rad, p.y + rad, 0f);

                _colors[v] = c;
                _colors[v + 1] = c;
                _colors[v + 2] = c;
                _colors[v + 3] = c;
            }

            _mesh.SetVertices(_verts);
            _mesh.SetColors(_colors);

            if (normT >= 1.15f)
            {
                _waveActive = false;
            }
        }
    }
}
