using System;
using System.Collections.Concurrent;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace Unity.AI.Assistant.Tools.Editor
{
    /// <summary>
    /// Serializes read-modify-write edits to the same file. The agent can issue several tool calls at
    /// once, and each runs without waiting for the others, so two edits on one file could both read the
    /// original content and the second write would drop the first edit.
    /// </summary>
    static class FileEditLock
    {
        static readonly ConcurrentDictionary<string, SemaphoreSlim> s_Locks =
            new(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Waits until no other edit holds <paramref name="path"/>. Dispose the result to release it.
        /// </summary>
        public static async Task<IDisposable> AcquireAsync(string path)
        {
            var key = Path.GetFullPath(path);
            var semaphore = s_Locks.GetOrAdd(key, _ => new SemaphoreSlim(1, 1));
            await semaphore.WaitAsync();
            return new Releaser(semaphore);
        }

        sealed class Releaser : IDisposable
        {
            SemaphoreSlim m_Semaphore;

            public Releaser(SemaphoreSlim semaphore) => m_Semaphore = semaphore;

            public void Dispose() => Interlocked.Exchange(ref m_Semaphore, null)?.Release();
        }
    }
}
