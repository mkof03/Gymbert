using Gymbert.Models.GymbertDB;
using Microsoft.EntityFrameworkCore;
using DbJob = Gymbert.Models.GymbertDB.Job;

namespace Gymbert.Data.DatabaseContext;

// These application-specific mappings survive re-scaffolding.
public partial class GymbertContext
{
    partial void OnModelCreatingPartial(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<User>().Property(user => user.Generation).IsConcurrencyToken();
        modelBuilder.Entity<DbJob>().Property(job => job.Revision).IsConcurrencyToken();

        // EF reverse engineering does not bring SQL check constraints into the model.
        modelBuilder.Entity<DbJob>().ToTable("Jobs", table => table.HasCheckConstraint("CK_Jobs_Attempts", "[Attempts] >= 0"));
        modelBuilder.Entity<Budget>().ToTable("Budget", table => table.HasCheckConstraint("CK_Budget_Calls", "[Calls] >= 0"));
    }
}
