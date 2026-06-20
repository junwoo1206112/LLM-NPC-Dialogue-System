using System;
using System.Collections.Generic;
using UnityEngine;

namespace Junwoo.LLMNPCDialogue
{
    /// <summary>
    /// [DEPRECATED] 메인 스레드 디스패처.
    /// v2에서는 LLMClient가 내부적으로 코루틴을 사용하므로 더 이상 필요하지 않습니다.
    /// 이전 버전과의 호환성을 위해 유지됩니다.
    /// </summary>
    [Obsolete("LLMClient v2는 코루틴 기반으로 동작하여 더 이상 UnityMainThreadDispatcher가 필요하지 않습니다.")]
    public class UnityMainThreadDispatcher : MonoBehaviour
    {
        private static UnityMainThreadDispatcher _instance;
        private static readonly object Lock = new object();
        private static bool _initialized;

        private readonly Queue<Action> _actions = new Queue<Action>();

        public static UnityMainThreadDispatcher Instance
        {
            get
            {
                if (_instance == null)
                {
                    var go = new GameObject("[UnityMainThreadDispatcher]");
                    _instance = go.AddComponent<UnityMainThreadDispatcher>();
                    DontDestroyOnLoad(go);
                }
                return _instance;
            }
        }

        private void Awake()
        {
            if (_instance == null)
            {
                _instance = this;
                DontDestroyOnLoad(gameObject);
                _initialized = true;
            }
            else if (_instance != this)
            {
                Destroy(gameObject);
            }
        }

        private void Update()
        {
            lock (Lock)
            {
                while (_actions.Count > 0)
                {
                    _actions.Dequeue()?.Invoke();
                }
            }
        }

        public static void RunOnMainThread(Action action)
        {
            if (action == null) return;

            if (_instance != null && _initialized)
            {
                lock (Lock)
                {
                    _instance._actions.Enqueue(action);
                }
            }
            else
            {
                Instance.RunOnMainThreadInternal(action);
            }
        }

        private void RunOnMainThreadInternal(Action action)
        {
            lock (Lock)
            {
                _actions.Enqueue(action);
            }
        }

        private void OnDestroy()
        {
            lock (Lock)
            {
                _actions.Clear();
            }
            if (_instance == this)
            {
                _instance = null;
                _initialized = false;
            }
        }
    }
}
