using System;
using System.Collections.Generic;
using Gymbert.Models.GymbertDB;
using Microsoft.EntityFrameworkCore;

namespace Gymbert.Data.DatabaseContext;

public partial class GymbertContext : DbContext
{
    public GymbertContext(DbContextOptions<GymbertContext> options)
        : base(options)
    {
    }

    public virtual DbSet<Budget> Budgets { get; set; }

    public virtual DbSet<ChatMessage> ChatMessages { get; set; }

    public virtual DbSet<Job> Jobs { get; set; }

    public virtual DbSet<User> Users { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ChatMessage>(entity =>
        {
            entity.Property(e => e.Id).ValueGeneratedNever();
        });

        modelBuilder.Entity<Job>(entity =>
        {
            entity.HasIndex(e => e.Due, "IX_Jobs_Due").HasFilter("([Due] IS NOT NULL)");
        });

        modelBuilder.Entity<User>(entity =>
        {
            entity.HasIndex(e => e.Link, "IX_Users_Link")
                .IsUnique()
                .HasFilter("([Link] IS NOT NULL)");

            entity.HasIndex(e => e.Telegram, "IX_Users_Telegram")
                .IsUnique()
                .HasFilter("([Telegram] IS NOT NULL)");
        });

        OnModelCreatingPartial(modelBuilder);
    }

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder);
}
