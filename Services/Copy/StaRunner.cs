using System;
using System.Threading;
using System.Threading.Tasks;

namespace QuranKemenag.Services.Copy;

/// <summary>
/// Menjalankan pekerjaan COM Office (Word / PowerPoint) pada thread STA
/// khusus supaya UI thread tidak terblokir selama Office bekerja.
///
/// Semua objek COM dibuat dan dipakai di DALAM satu delegate di thread yang
/// sama, jadi tidak ada objek COM yang melintasi thread/apartment.
/// Exception dari delegate diteruskan ke pemanggil lewat Task.
/// </summary>
public static class StaRunner
{
    public static Task<T> RunAsync<T>(Func<T> work)
    {
        ArgumentNullException.ThrowIfNull(work);

        var completion =
            new TaskCompletionSource<T>(
                TaskCreationOptions.RunContinuationsAsynchronously);

        var thread = new Thread(() =>
        {
            try
            {
                completion.SetResult(work());
            }
            catch (Exception ex)
            {
                completion.SetException(ex);
            }
        })
        {
            IsBackground = true,
            Name = "Copy-Office-STA"
        };

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();

        return completion.Task;
    }
}
