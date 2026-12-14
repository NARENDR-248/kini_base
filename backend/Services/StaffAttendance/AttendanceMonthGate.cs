using System.Collections.Concurrent;
using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using TalentSphereAPI.Data;

namespace TalentSphereAPI.Services.StaffAttendance
{
    /// <summary>
    /// Step 6: serializes everything that writes inside an institute's month with locking that month, so an attendance
    /// change or teaching review can't slip in between the lock's checks and its commit. Writers enter the gate, check
    /// the lock, write and save, then leave. On MySQL this is a named lock per institute and month (GET_LOCK), held on
    /// the request's DbContext connection, so it also works across server processes; otherwise an in-process lock.
    /// </summary>
    public interface IAttendanceMonthGate
    {
        Task<IAsyncDisposable> EnterAsync(int organizationId, IEnumerable<DateOnly> dates, CancellationToken ct = default);
        Task<bool> IsLockedAsync(int organizationId, DateOnly date, CancellationToken ct = default);
    }

    public class AttendanceMonthGate : IAttendanceMonthGate
    {
        public const int WaitSeconds = 15;
        private static readonly ConcurrentDictionary<string, SemaphoreSlim> Local = new();
        private readonly ApplicationDbContext _db;

        public AttendanceMonthGate(ApplicationDbContext db) => _db = db;

        public static string Name(int org, int year, int month) => $"kini_att_month_{org}_{year:D4}{month:D2}";

        public Task<bool> IsLockedAsync(int organizationId, DateOnly date, CancellationToken ct = default) =>
            _db.AttendanceMonthLocks.AsNoTracking()
                .AnyAsync(l => l.OrganizationId == organizationId && l.Year == date.Year && l.Month == date.Month, ct);

        public async Task<IAsyncDisposable> EnterAsync(int organizationId, IEnumerable<DateOnly> dates, CancellationToken ct = default)
        {
            // Always in the same order, so two writers spanning several months can't deadlock.
            var names = dates.Select(d => Name(organizationId, d.Year, d.Month)).Distinct().OrderBy(n => n, StringComparer.Ordinal).ToList();
            if (_db.Database.IsRelational() && _db.Database.ProviderName?.Contains("MySql", StringComparison.OrdinalIgnoreCase) == true)
                return await DatabaseLock.EnterAsync(_db, names, ct);

            var held = new List<SemaphoreSlim>();
            try
            {
                foreach (var n in names)
                {
                    var s = Local.GetOrAdd(n, _ => new SemaphoreSlim(1, 1));
                    if (!await s.WaitAsync(TimeSpan.FromSeconds(WaitSeconds), ct)) throw Busy();
                    held.Add(s);
                }
            }
            catch
            {
                foreach (var s in held) s.Release();
                throw;
            }
            return new LocalLock(held);
        }

        internal static StaffAttendanceException Busy() =>
            StaffAttendanceException.Conflict("MONTH_BUSY", "This month is being locked or changed by someone else. Try again in a moment.");

        private sealed class LocalLock : IAsyncDisposable
        {
            private List<SemaphoreSlim>? _held;
            public LocalLock(List<SemaphoreSlim> held) => _held = held;
            public ValueTask DisposeAsync()
            {
                var h = Interlocked.Exchange(ref _held, null);
                if (h != null) foreach (var s in h) s.Release();
                return ValueTask.CompletedTask;
            }
        }

        private sealed class DatabaseLock : IAsyncDisposable
        {
            private readonly ApplicationDbContext _db;
            private readonly List<string> _names = new();
            private bool _done;

            private DatabaseLock(ApplicationDbContext db) => _db = db;

            public static async Task<IAsyncDisposable> EnterAsync(ApplicationDbContext db, List<string> names, CancellationToken ct)
            {
                var gate = new DatabaseLock(db);
                await db.Database.OpenConnectionAsync(ct);
                try
                {
                    foreach (var n in names)
                    {
                        var got = await gate.ScalarAsync("SELECT GET_LOCK(@n, @w)", n, ct);
                        if (got != 1) throw Busy();
                        gate._names.Add(n);
                    }
                }
                catch
                {
                    await gate.DisposeAsync();
                    throw;
                }
                return gate;
            }

            private async Task<long?> ScalarAsync(string sql, string name, CancellationToken ct)
            {
                var conn = _db.Database.GetDbConnection();
                await using var cmd = conn.CreateCommand();
                cmd.CommandText = sql;
                cmd.Transaction = _db.Database.CurrentTransaction?.GetDbTransaction();
                var p = cmd.CreateParameter();
                p.ParameterName = "@n";
                p.Value = name;
                cmd.Parameters.Add(p);
                if (sql.Contains("@w"))
                {
                    var w = cmd.CreateParameter();
                    w.ParameterName = "@w";
                    w.Value = WaitSeconds;
                    cmd.Parameters.Add(w);
                }
                var v = await cmd.ExecuteScalarAsync(ct);
                return v == null || v is DBNull ? null : Convert.ToInt64(v);
            }

            public async ValueTask DisposeAsync()
            {
                if (_done) return;
                _done = true;
                try
                {
                    if (_db.Database.GetDbConnection().State == ConnectionState.Open)
                        foreach (var n in Enumerable.Reverse(_names))
                            await ScalarAsync("SELECT RELEASE_LOCK(@n)", n, CancellationToken.None);
                }
                finally
                {
                    await _db.Database.CloseConnectionAsync();
                }
            }
        }
    }
}
