using System;
using System.Collections.Generic;

namespace ArrowGo.Core
{
    /// <summary>
    /// Bounded, zero-GC object pool that enforces a strict maximum pooled capacity
    /// and cleans up excess items rather than allowing unbounded runtime growth.
    /// </summary>
    public sealed class BoundedPool<T> where T : class
    {
        private readonly Stack<T> _pool;
        private readonly Func<T> _factory;
        private readonly Action<T> _onRelease;
        private readonly Action<T> _onDestroy;
        private readonly int _maxCapacity;

        public int Count => _pool.Count;
        public int MaxCapacity => _maxCapacity;

        public BoundedPool(
            int maxCapacity,
            Func<T> factory,
            Action<T> onRelease = null,
            Action<T> onDestroy = null,
            int prewarmCount = 0)
        {
            _maxCapacity = Math.Max(1, maxCapacity);
            _factory = factory ?? throw new ArgumentNullException(nameof(factory));
            _onRelease = onRelease;
            _onDestroy = onDestroy;
            _pool = new Stack<T>(_maxCapacity);

            int warm = Math.Min(prewarmCount, _maxCapacity);
            for (int i = 0; i < warm; i++)
            {
                var item = _factory();
                _onRelease?.Invoke(item);
                _pool.Push(item);
            }
        }

        public T Rent()
        {
            return _pool.Count > 0 ? _pool.Pop() : _factory();
        }

        public void Return(T item)
        {
            if (item == null) return;
            _onRelease?.Invoke(item);
            if (_pool.Count < _maxCapacity)
            {
                _pool.Push(item);
            }
            else
            {
                _onDestroy?.Invoke(item);
            }
        }

        public void Clear()
        {
            while (_pool.Count > 0)
            {
                var item = _pool.Pop();
                _onDestroy?.Invoke(item);
            }
        }
    }
}
