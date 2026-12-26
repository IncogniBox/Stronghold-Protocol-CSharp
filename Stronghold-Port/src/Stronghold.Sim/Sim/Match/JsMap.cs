// Stronghold.Sim / Match/JsMap.cs
//
// JS `Map` 的最小等价物（对局层大量依赖「插入顺序」与外键类型）：Set 保留首次插入位置、Delete 后重新 Set 排到末尾。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public sealed class JsMap<T>
    {
        readonly Dictionary<string, T> _d = new Dictionary<string, T>(StringComparer.Ordinal);
        readonly List<string> _keys = new List<string>();

        public int Count => _d.Count;
        public bool Has(string k) => k != null && _d.ContainsKey(k);
        public T Get(string k) => k != null && _d.TryGetValue(k, out var v) ? v : default;

        public T Set(string k, T v)
        {
            if (!_d.ContainsKey(k)) _keys.Add(k);
            _d[k] = v;
            return v;
        }

        public bool Delete(string k)
        {
            if (k == null || !_d.Remove(k)) return false;
            _keys.Remove(k);
            return true;
        }

        public IEnumerable<string> Keys => _keys;
        public IEnumerable<T> Values => _keys.Select(k => _d[k]);
        public IEnumerable<KeyValuePair<string, T>> Entries => _keys.Select(k => new KeyValuePair<string, T>(k, _d[k]));
        public void Clear() { _d.Clear(); _keys.Clear(); }
    }
}
