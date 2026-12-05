using MedicalApi.Models;
using Microsoft.EntityFrameworkCore;

namespace MedicalApi.Data;

public sealed class MedicalDbContext(DbContextOptions<MedicalDbContext> options) : DbContext(options)
{
    public DbSet<Account> Accounts => Set<Account>();
    public DbSet<Patient> Patients => Set<Patient>();
    public DbSet<Spravka> Spravki => Set<Spravka>();
    public DbSet<SpravkaType> SpravkaTypes => Set<SpravkaType>();
    public DbSet<Appointment> Appointments => Set<Appointment>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<Account>(entity =>
        {
            entity.HasIndex(a => a.Login).IsUnique();
            entity.HasOne<Patient>().WithOne().HasForeignKey<Account>(a => a.PatientId)
                .OnDelete(DeleteBehavior.SetNull);
            entity.Property(a => a.Revision).IsConcurrencyToken();
        });

        model.Entity<Patient>(entity =>
        {
            entity.HasIndex(p => p.Pin).IsUnique();
            entity.Property(p => p.Revision).IsConcurrencyToken();
            entity.Property(p => p.BirthDate).HasColumnType("date");

        });

        model.Entity<SpravkaType>().HasData(ClinicData.SpravkaTypes);

        model.Entity<Spravka>(entity =>
        {
            entity.HasOne<Patient>().WithMany().HasForeignKey(s => s.PatientId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<SpravkaType>().WithMany().HasForeignKey(s => s.SpravkaTypeId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.Property(s => s.IssuedAt).HasColumnType("timestamp without time zone");

        });

        model.Entity<Appointment>(entity =>
        {
            entity.HasOne<Patient>().WithMany().HasForeignKey(a => a.PatientId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.Property(a => a.ScheduledAt).HasColumnType("timestamp with time zone");
        });
    }
}
