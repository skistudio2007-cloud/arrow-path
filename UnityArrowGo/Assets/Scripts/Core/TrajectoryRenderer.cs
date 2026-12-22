using UnityEngine;

namespace ArrowGo.Core
{
    /// <summary>
    /// Renders the dashed trajectory line when the player presses and holds an arrow.
    /// Slate (#64748b) when unobstructed, Red (#ef4444) stopping at the exact blocker cell when blocked!
    /// </summary>
    public sealed class TrajectoryRenderer : MonoBehaviour
    {
        private MeshFilter _meshFilter;
        private MeshRenderer _meshRenderer;
        private Mesh _mesh;
        private readonly SnakeGeometryScratch _scratch = new SnakeGeometryScratch();

        public void EnsureInitialized(Material dashedMaterial)
        {
            if (_meshFilter != null) return;
            _meshFilter = gameObject.AddComponent<MeshFilter>();
            _meshRenderer = gameObject.AddComponent<MeshRenderer>();
            _meshRenderer.sharedMaterial = dashedMaterial;
            _meshRenderer.sortingOrder = 5;
            _meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _meshRenderer.receiveShadows = false;

            _mesh = new Mesh { name = "TrajectoryGuideMesh" };
            _mesh.MarkDynamic();
            _meshFilter.sharedMesh = _mesh;
            gameObject.SetActive(false);
        }

        public void Show(Vector2 start, Vector2 end, bool isBlocked, bool isDarkMode)
        {
            Color col = isBlocked
                ? (isDarkMode ? new Color(0.97f, 0.44f, 0.44f, 0.65f) : new Color(0.94f, 0.27f, 0.27f, 0.58f))
                : (isDarkMode ? new Color(0.58f, 0.64f, 0.72f, 0.48f) : new Color(0.39f, 0.45f, 0.55f, 0.44f));

            SnakeGeometry2D.BuildDashedLineMesh(_mesh, _scratch, start, end, 1.35f, col, drawEndMarker: isBlocked);
            gameObject.SetActive(true);
        }

        public void Hide()
        {
            if (gameObject.activeSelf)
            {
                _mesh?.Clear();
                gameObject.SetActive(false);
            }
        }
    }
}
