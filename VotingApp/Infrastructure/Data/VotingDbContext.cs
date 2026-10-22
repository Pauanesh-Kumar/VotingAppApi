using Microsoft.EntityFrameworkCore;
using System.Data.Common;
using VotingApp.Core.Entities;

namespace VotingApp.Infrastructure.Data
{
    public class VotingDbContext: DbContext
    {
        public DbSet<Voter> Voters => Set<Voter>();
        public DbSet<Candidate> Candidates => Set<Candidate>();
        public DbSet<Vote> Votes => Set<Vote>();

        public VotingDbContext(DbContextOptions<VotingDbContext> Options) : base(Options) { }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            //Vote
            modelBuilder.Entity<Vote>(entity =>
            {
                //Properties
                entity.Property(e => e.VoterId).IsRequired();
                entity.Property(e => e.CandidateId).IsRequired();
                entity.Property(e => e.Timestamp).HasDefaultValueSql("GETUTCDATE()");

               //Indexes
               entity.HasIndex(idx => idx.VoterId)
               .IsUnique()  // Critical: Prevent double voting at DB level
               .HasDatabaseName("IX_Votes_VoterId");
                   
                entity
                    .HasIndex(idx => idx.CandidateId)
                    .HasDatabaseName("IX_Votes_CandidateId"); ;

                entity
                    .HasIndex(idx => idx.Timestamp)
                    .HasDatabaseName("IX_Votes_Timestamp"); ;
            });

            modelBuilder.Entity<Vote>()
                .HasIndex(idx => idx.VoterId)
                .IsUnique(); // Critical: Prevent double voting at DB level

            modelBuilder.Entity<Vote>()
                .HasIndex(idx => idx.CandidateId);


            modelBuilder.Entity<Vote>()
                .HasIndex(idx => idx.Timestamp);

            
            //Candidate
            modelBuilder.Entity<Candidate>(cdt =>
            {
                // Property configurations
                cdt.Property(e => e.Name)
                      .IsRequired()
                      .HasMaxLength(100)
                      .HasColumnType("varchar(100)"); // More precise than just HasColumnType

                cdt.Property(e => e.VoteCount)
                      .HasDefaultValue(0);

                cdt.Property(e => e.RowVersion)
                      .IsRowVersion()                  // Configures as concurrency token
                      .ValueGeneratedOnAddOrUpdate();  // Recommended for [Timestamp]

                // Index on Name for faster lookups and uniqueness if needed
                cdt.HasIndex(e => e.Name)
                      .IsUnique()          // Optional: Prevent duplicate candidate names
                      .HasDatabaseName("IX_Candidate_Name");
            });

            //Voter
            modelBuilder.Entity<Voter>(vt =>
            {
                // Property configurations
                vt.Property(e => e.Name)
                      .IsRequired()
                      .HasMaxLength(100)
                      .HasColumnType("varchar(100)"); // More precise than just HasColumnType

                vt.Property(e => e.HasVoted)
                      .HasDefaultValue(0);

                vt.Property(e => e.RowVersion)
                      .IsRowVersion()                  // Configures as concurrency token
                      .ValueGeneratedOnAddOrUpdate();  // Recommended for [Timestamp]

                // Index on Name for faster lookups and uniqueness if needed
                vt.HasIndex(e => e.Name)
                      .IsUnique()          // Optional: Prevent duplicate candidate names
                      .HasDatabaseName("IX_Voter_Name");
            });
              
           base.OnModelCreating(modelBuilder);
        }

    }
}
