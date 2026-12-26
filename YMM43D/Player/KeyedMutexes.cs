using Vortice.DXGI;

namespace YMM43D.Player
{
    internal static unsafe class KeyedMutexes
    {
        public const ulong WriteKey = 0;
        public const ulong ReadKey = 1;

        private const int AcquireSyncSlot = 8;
        private const uint SyncTimeoutMs = 500;

        public static bool TryAcquire(IDXGIKeyedMutex mutex, ulong key)
        {
            var pointer = mutex.NativePointer;
            var acquire = (delegate* unmanaged[Stdcall]<nint, ulong, uint, int>)(*(nint**)pointer)[AcquireSyncSlot];

            return acquire(pointer, key, SyncTimeoutMs) == 0;
        }
    }
}