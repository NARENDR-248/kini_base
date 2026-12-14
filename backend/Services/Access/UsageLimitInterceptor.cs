using System.Collections.Concurrent;
using System.Data;
using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Storage;
using TalentSphereAPI.Data;
using TalentSphereAPI.Models;

namespace TalentSphereAPI.Services.Access
{
    /// <summary>
    /// Enforces usage limits for every way records are created (forms, imports, enrollment
    /// approval, future code): before EF saves new students, mentors, employees, branches,
    /// courses or batches, it locks that organization's resource, counts, and refuses the save
    /// if the limit would be exceeded. Existing records are never touched.
    ///
    /// Concurrency: on MySQL a named lock (GET_LOCK) is held on the saving connection from the
    /// count until the insert finishes, so parallel requests (even across servers) can't both
    /// pass. Other providers (tests) use an in-process lock.
    /// </summary>
    public sealed class UsageLimitInterceptor : SaveChangesInterceptor
    {
        private static readonly ConcurrentDictionary<string, SemaphoreSlim> LocalLocks = new();
        // Locks to release when this context's save ends (kept per context, not per async flow).
        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<DbContext, List<Action>> Releases = new();

        private static LimitedResource? ResourceOf(object entity) => entity switch
        {
            Student => LimitedResource.Students,
            Mentor => LimitedResource.Mentors,
            Employee => LimitedResource.Employees,
            Branch => LimitedResource.Branches,
            Course => LimitedResource.Courses,
            Batch => LimitedResource.Batches,
            _ => null
        };

        private static int OrganizationOf(object entity) => entity switch
        {
            Student s => s.OrganizationId,
            Mentor m => m.OrganizationId,
            Employee e => e.OrganizationId,
            Branch b => b.OrganizationId,
            Course c => c.OrganizationId,
            Batch b => b.OrganizationId,
            _ => 0
        };

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken ct = default)
        {
            if (eventData.Context is ApplicationDbContext db)
                await CheckAsync(db, ct);
            return result;
        }

        public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
        {
            if (eventData.Context is ApplicationDbContext db)
                CheckAsync(db, CancellationToken.None).GetAwaiter().GetResult();
            return result;
        }

        public override ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData eventData, int result, CancellationToken ct = default)
        {
            ReleaseAll(eventData.Context);
            return ValueTask.FromResult(result);
        }

        public override int SavedChanges(SaveChangesCompletedEventData eventData, int result)
        {
            ReleaseAll(eventData.Context);
            return result;
        }

        public override Task SaveChangesFailedAsync(DbContextErrorEventData eventData, CancellationToken ct = default)
        {
            ReleaseAll(eventData.Context);
            return Task.CompletedTask;
        }

        public override void SaveChangesFailed(DbContextErrorEventData eventData) => ReleaseAll(eventData.Context);

        private static async Task CheckAsync(ApplicationDbContext db, CancellationToken ct)
        {
            var added = db.ChangeTracker.Entries()
                .Where(e => e.State == EntityState.Added && ResourceOf(e.Entity) != null)
                .GroupBy(e => (Org: OrganizationOf(e.Entity), Resource: ResourceOf(e.Entity)!.Value))
                .Where(g => g.Key.Org > 0)
                .Select(g => (g.Key.Org, g.Key.Resource, Count: g.Count()))
                .OrderBy(g => g.Org).ThenBy(g => g.Resource)   // fixed order: no lock-order deadlocks
                .ToList();
            if (added.Count == 0) return;

            try
            {
                foreach (var (org, resource, count) in added)
                {
                    await AcquireAsync(db, $"kini-limit:{org}:{resource}", ct);
                    var limit = (await UsageLimitRules.EvaluateAsync(db, org, withUsage: false, ct)).First(l => l.Resource == resource).Limit;
                    if (limit is not int max) continue;
                    var used = await UsageLimitRules.CountAsync(db, org, resource, ct);
                    if (used + count > max)
                        throw new UsageLimitExceededException(resource, max, used);
                }
            }
            catch
            {
                ReleaseAll(db);
                throw;
            }
        }

        private static async Task AcquireAsync(ApplicationDbContext db, string name, CancellationToken ct)
        {
            var releases = Releases.GetValue(db, _ => new List<Action>());
            if (db.Database.IsRelational())
            {
                // The lock belongs to this connection: keep it open until the save finishes.
                await db.Database.OpenConnectionAsync(ct);
                var connection = db.Database.GetDbConnection();
                await using (var cmd = connection.CreateCommand())
                {
                    cmd.CommandText = "SELECT GET_LOCK(@name, 10)";
                    var p = cmd.CreateParameter();
                    p.ParameterName = "@name";
                    p.Value = name;
                    cmd.Parameters.Add(p);
                    cmd.Transaction = db.Database.CurrentTransaction?.GetDbTransaction();
                    var got = Convert.ToInt32(await cmd.ExecuteScalarAsync(ct) ?? 0);
                    if (got != 1) throw new TimeoutException("Another request is creating records for this organization. Please try again.");
                }
                releases.Add(() =>
                {
                    try
                    {
                        using var cmd = connection.CreateCommand();
                        cmd.CommandText = "SELECT RELEASE_LOCK(@name)";
                        var p = cmd.CreateParameter();
                        p.ParameterName = "@name";
                        p.Value = name;
                        cmd.Parameters.Add(p);
                        cmd.Transaction = db.Database.CurrentTransaction?.GetDbTransaction();
                        cmd.ExecuteScalar();
                    }
                    catch (DbException) { /* the lock ends with the connection anyway */ }
                    finally
                    {
                        db.Database.CloseConnection();
                    }
                });
            }
            else
            {
                var gate = LocalLocks.GetOrAdd(name, _ => new SemaphoreSlim(1, 1));
                if (!await gate.WaitAsync(TimeSpan.FromSeconds(10), ct))
                    throw new TimeoutException("Another request is creating records for this organization. Please try again.");
                releases.Add(() => gate.Release());
            }
        }

        private static void ReleaseAll(DbContext? db)
        {
            if (db == null || !Releases.TryGetValue(db, out var releases)) return;
            Releases.Remove(db);
            for (var i = releases.Count - 1; i >= 0; i--) releases[i]();
        }
    }
}
