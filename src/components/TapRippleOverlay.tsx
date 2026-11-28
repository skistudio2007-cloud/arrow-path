import React, { useEffect, useRef } from 'react';

const POOL_SIZE = 6;

interface TapRippleOverlayProps {
  isDarkMode?: boolean;
}

/**
 * Lightweight, GPU-composited global tap ripple overlay.
 * Uses a fixed 6-node DOM pool + Web Animations API so tapping anywhere in the
 * app creates zero React re-renders, zero DOM churn, and zero GC overhead.
 */
export const TapRippleOverlay: React.FC<TapRippleOverlayProps> = ({
  isDarkMode = false,
}) => {
  const poolRefs = useRef<(HTMLSpanElement | null)[]>([]);
  const animRefs = useRef<(Animation | null)[]>([]);
  const nextIndexRef = useRef(0);

  useEffect(() => {
    const handlePointerDown = (e: PointerEvent) => {
      if (e.pointerType === 'mouse' && e.button !== 0) return;
      if (!Number.isFinite(e.clientX) || !Number.isFinite(e.clientY)) return;

      const idx = nextIndexRef.current;
      nextIndexRef.current = (idx + 1) % POOL_SIZE;

      const el = poolRefs.current[idx];
      if (!el) return;

      try {
        animRefs.current[idx]?.cancel();
      } catch {}

      const x = e.clientX;
      const y = e.clientY;

      if (typeof el.animate === 'function') {
        animRefs.current[idx] = el.animate(
          [
            {
              transform: `translate3d(${x}px, ${y}px, 0) translate(-50%, -50%) scale(0.32)`,
              opacity: 0.72,
            },
            {
              transform: `translate3d(${x}px, ${y}px, 0) translate(-50%, -50%) scale(1.4)`,
              opacity: 0,
            },
          ],
          {
            duration: 300,
            easing: 'cubic-bezier(0.22, 1, 0.36, 1)',
            fill: 'forwards',
          }
        );
      }
    };

    window.addEventListener('pointerdown', handlePointerDown, {
      capture: true,
      passive: true,
    });

    return () => {
      window.removeEventListener('pointerdown', handlePointerDown, {
        capture: true,
      });
      animRefs.current.forEach((anim) => {
        try {
          anim?.cancel();
        } catch {}
      });
    };
  }, []);

  return (
    <div
      aria-hidden="true"
      className="fixed inset-0 pointer-events-none z-[9998] overflow-hidden"
    >
      {Array.from({ length: POOL_SIZE }).map((_, idx) => (
        <span
          key={idx}
          ref={(el) => {
            poolRefs.current[idx] = el;
          }}
          style={{
            position: 'fixed',
            top: 0,
            left: 0,
            width: 30,
            height: 30,
            borderRadius: '9999px',
            opacity: 0,
            willChange: 'transform, opacity',
            border: isDarkMode
              ? '2px solid rgba(129, 140, 248, 0.6)'
              : '2px solid rgba(82, 102, 252, 0.52)',
            backgroundColor: isDarkMode
              ? 'rgba(129, 140, 248, 0.12)'
              : 'rgba(82, 102, 252, 0.08)',
            pointerEvents: 'none',
          }}
        />
      ))}
    </div>
  );
};
