using System;
using System.Collections;

#if MELONLOADER
using MelonLoader;
#elif BEPINEX
using Il2CppInterop.Runtime.Injection;
using BepInEx.Unity.IL2CPP.Utils.Collections;
using UnityEngine;
#endif

namespace Magnetar_Client;

#pragma warning disable CS1591 // Missing XML comment for publicly visible type or member
public interface ICoroutineHandle
{
    bool IsRunning { get; }
    void Stop();
}
#pragma warning restore CS1591 // Missing XML comment for publicly visible type or member

/// <summary>
/// Coroutine Manager that supports running coroutines on both mod loaders
/// </summary>
public static class CoroutineManager
{
#if BEPINEX
    private static CoroutineRunner _runner;
    private static bool _typeRegistered = false;

    private class CoroutineRunner : MonoBehaviour
    {
        public CoroutineRunner(IntPtr ptr) : base(ptr) { }
    }

    private static CoroutineRunner Runner
    {
        get
        {
            if (_runner == null)
            {
                if (!_typeRegistered)
                {
                    ClassInjector.RegisterTypeInIl2Cpp<CoroutineRunner>();
                    _typeRegistered = true;
                }

                GameObject runnerObj = new("Magnetar_CoroutineRunner");
                UnityEngine.Object.DontDestroyOnLoad(runnerObj);
                runnerObj.hideFlags = HideFlags.HideAndDontSave;

                _runner = runnerObj.AddComponent<CoroutineRunner>();
            }
            return _runner;
        }
    }

    private class BepInExCoroutineHandle : ICoroutineHandle
    {
        private Coroutine _coroutine;
        private readonly CoroutineRunner _owner;

        public bool IsRunning => _coroutine != null;

        public BepInExCoroutineHandle(CoroutineRunner owner, Coroutine coroutine)
        {
            _owner = owner;
            _coroutine = coroutine;
        }

        public void Stop()
        {
            if (_coroutine != null && _owner != null)
            {
                _owner.StopCoroutine(_coroutine);
                _coroutine = null;
            }
        }
    }
#elif MELONLOADER
    private class MelonCoroutineHandle : ICoroutineHandle
    {
        private object _melonToken;

        public bool IsRunning => _melonToken != null;

        public MelonCoroutineHandle(object melonToken)
        {
            _melonToken = melonToken;
        }

        public void Stop()
        {
            if (_melonToken != null)
            {
                MelonCoroutines.Stop(_melonToken);
                _melonToken = null;
            }
        }
    }
#endif

    /// <summary>
    /// Starts a Coroutine.
    /// </summary>
    /// <exception cref="ArgumentNullException"></exception>
    public static ICoroutineHandle Start(IEnumerator routine)
    {
        if (routine == null) throw new ArgumentNullException(nameof(routine));

#if MELONLOADER
        object token = MelonCoroutines.Start(routine);
        return new MelonCoroutineHandle(token);

#elif BEPINEX
        Coroutine coroutine = Runner.StartCoroutine(routine.WrapToIl2Cpp());
        return new BepInExCoroutineHandle(Runner, coroutine);

#else
        throw new PlatformNotSupportedException("Neither MELONLOADER nor BEPINEX compilation symbols are set.");
#endif
    }

    /// <summary>
    /// Stops a routine.
    /// </summary>
    /// <param name="handle"></param>
    public static void Stop(ICoroutineHandle handle)
    {
        handle?.Stop();
    }
}