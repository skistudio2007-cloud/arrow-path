using ArrowGo.Core;
using UnityEngine;
using UnityEngine.UI;

namespace ArrowGo.UI
{
    /// <summary>
    /// Pooled zero-GC UI confetti burst replicating src/utils/confettiHelper.ts + App.tsx colors.
    /// Supports both full level-completion black/blue confetti bursts and 25%/50%/75% micro-confetti!
    /// </summary>
    public sealed class ConfettiSystem : MonoBehaviour
    {
        private const int PoolSize = 56;

        private struct Particle
        {
            public RectTransform rt;
            public Image img;
            public Vector2 pos;
            public Vector2 vel;
            public float rot;
            public float rotVel;
            public float life;
            public float maxLife;
            public bool active;
        }

        private readonly Particle[] _pool = new Particle[PoolSize];
        private RectTransform _root;
        private int _nextCursor;

        // Exact App.tsx level completion colors (Black & Blue theme)
        public static readonly Color[] CelebrationPalette =
        {
            GameConstants.Hex("#0A0A0A"),
            GameConstants.Hex("#1E293B"),
            GameConstants.Hex("#2563EB"),
            GameConstants.Hex("#3B82F6"),
            GameConstants.Hex("#1D4ED8"),
            GameConstants.Hex("#60A5FA"),
            Color.white
        };

        // Vibrant smiley milestone micro-confetti palette
        public static readonly Color[] MilestonePalette =
        {
            GameConstants.Hex("#FBBF24"),
            GameConstants.Hex("#FB7185"),
            GameConstants.Hex("#38BDF8"),
            GameConstants.Hex("#34D399"),
            GameConstants.Hex("#A78BFA"),
            GameConstants.Hex("#FB923C")
        };

        public void Initialize(Transform parentCanvas)
        {
            _root = UiFactory.CreateRect("ConfettiLayer", parentCanvas);
            UiFactory.StretchFill(_root);
            _root.SetAsLastSibling();

            Sprite spr = UiSpriteLibrary.UiSprite("confetti_rect") ?? ProceduralUiSprites.Rounded16;
            for (int i = 0; i < PoolSize; i++)
            {
                var rt = UiFactory.CreateRect($"Conf_{i}", _root);
                rt.anchorMin = new Vector2(0.5f, 0.5f);
                rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(10f, 5.5f);
                var img = rt.gameObject.AddComponent<Image>();
                img.sprite = spr;
                img.raycastTarget = false;
                rt.gameObject.SetActive(false);
                _pool[i] = new Particle { rt = rt, img = img, active = false };
            }
        }

        public void Burst(int count, Color[] palette, float spreadSpeed = 340f, Vector2 originLocal = default)
        {
            if (_root == null || palette == null || palette.Length == 0) return;
            _root.SetAsLastSibling();
            int n = Mathf.Clamp(count, 1, PoolSize);
            for (int i = 0; i < n; i++)
            {
                var p = _pool[_nextCursor];
                _nextCursor = (_nextCursor + 1) % PoolSize;

                float angle = Random.Range(25f, 155f) * Mathf.Deg2Rad;
                if (Random.value < 0.35f) angle = Random.Range(0f, Mathf.PI * 2f);
                float speed = Random.Range(spreadSpeed * 0.45f, spreadSpeed * 1.15f);

                p.pos = originLocal + new Vector2(Random.Range(-14f, 14f), Random.Range(-10f, 10f));
                p.vel = new Vector2(Mathf.Cos(angle) * speed, Mathf.Sin(angle) * speed + 90f);
                p.rot = Random.Range(0f, 360f);
                p.rotVel = Random.Range(-420f, 420f);
                p.life = 0f;
                p.maxLife = Random.Range(1.05f, 1.72f);
                p.active = true;

                p.img.color = palette[Random.Range(0, palette.Length)];
                float scale = Random.Range(0.75f, 1.35f);
                p.rt.sizeDelta = new Vector2(Random.Range(8f, 13f) * scale, Random.Range(4.5f, 7f) * scale);
                p.rt.anchoredPosition = p.pos;
                p.rt.localRotation = Quaternion.Euler(0f, 0f, p.rot);
                p.rt.gameObject.SetActive(true);
                _pool[(_nextCursor + PoolSize - 1) % PoolSize] = p;
            }
        }

        public void Clear()
        {
            for (int i = 0; i < PoolSize; i++)
            {
                if (_pool[i].active)
                {
                    _pool[i].active = false;
                    _pool[i].rt.gameObject.SetActive(false);
                }
            }
        }

        private void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            for (int i = 0; i < PoolSize; i++)
            {
                if (!_pool[i].active) continue;
                var p = _pool[i];
                p.life += dt;
                if (p.life >= p.maxLife)
                {
                    p.active = false;
                    p.rt.gameObject.SetActive(false);
                    _pool[i] = p;
                    continue;
                }

                // Air drag + soft gravity + flutter rotation
                p.vel.x *= Mathf.Exp(-1.6f * dt);
                p.vel.y -= 490f * dt;
                p.pos += p.vel * dt;
                p.rot += p.rotVel * dt;

                float fadeStart = p.maxLife * 0.65f;
                float alpha = p.life > fadeStart ? Mathf.Clamp01(1f - (p.life - fadeStart) / (p.maxLife - fadeStart)) : 1f;
                Color c = p.img.color;
                c.a = alpha;
                p.img.color = c;

                // Simulate 3D flip tumble using localScale.y cos
                float flip = Mathf.Abs(Mathf.Cos(p.life * 9f + i));
                p.rt.anchoredPosition = p.pos;
                p.rt.localRotation = Quaternion.Euler(0f, 0f, p.rot);
                p.rt.localScale = new Vector3(1f, Mathf.Max(0.22f, flip), 1f);
                _pool[i] = p;
            }
        }
    }
}
