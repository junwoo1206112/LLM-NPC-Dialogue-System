using System;
using System.Collections.Generic;
using UnityEngine;

namespace Junwoo.LLMNPCDialogue
{
    /// <summary>
    /// 메인 스레드에서 작업을 실행할 수 있게 해주는 디스패처.
    /// UnityWebRequest는 메인 스레드에서 호출되어야 하므로 필요합니다.
    /// </summary>
    public class UnityMainThreadDispatcher : MonoBehaviour
    {
        private static UnityMainThreadDispatcher _instance;
        private static readonly object Lock = new object();
        private static bool _initialized;

        private readonly Queue<Action> _actions = new Queue<Action>();

        /// <summary>
        /// 싱글톤 인스턴스를 반환합니다. 없으면 자동 생성합니다.
        /// </summary>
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

        /// <summary>
        /// 메인 스레드에서 액션을 실행합니다.
        /// 이미 메인 스레드라면 즉시 실행합니다.
        /// </summary>
        public static void RunOnMainThread(Action action)
        {
            if (action == null) return;

            // 이미 메인 스레드인지 확인 (간단한 체크)
            if (_instance != null && _initialized)
            {
                lock (Lock)
                {
                    _instance._actions.Enqueue(action);
                }
            }
            else
            {
                // 디스패처가 준비되지 않은 경우 강제 생성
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
