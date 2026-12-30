using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace IndependenceWar
{
    /// <summary>
    /// 기다림과 움직임을 매 프레임 진행한다. 플레이를 멈추면 함께 멈추므로 남은 연출이 에디터에 새지 않는다.
    /// </summary>
    public sealed class Clock
    {
        sealed class Item { public float Time, Length; public Action<float> Step; public TaskCompletionSource<bool> Done; }
        readonly List<Item> items = new List<Item>();

        public Task Wait(float seconds) => Tween(seconds, null);

        /// <summary>length초 동안 0에서 1까지 step을 부른다.</summary>
        public Task Tween(float length, Action<float> step)
        {
            var i = new Item { Length = Mathf.Max(.0001f, length), Step = step, Done = new TaskCompletionSource<bool>() };
            items.Add(i);
            return i.Done.Task;
        }

        public void Tick(float dt)
        {
            for (int n = items.Count - 1; n >= 0; n--)
            {
                if (n >= items.Count) continue;
                var i = items[n];
                i.Time += dt;
                float p = Mathf.Clamp01(i.Time / i.Length);
                i.Step?.Invoke(p);
                if (p < 1) continue;
                items.Remove(i);
                i.Done.TrySetResult(true);
            }
        }
    }
}
