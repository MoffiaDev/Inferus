using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Content.Server.Database;

public static class InferusEconomyModel
{
    public static void Configure(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<InferusCharacterBalance>(entity =>
        {
            entity.HasOne(e => e.Profile)
                .WithOne()
                .HasForeignKey<InferusCharacterBalance>(e => e.ProfileId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.Property(e => e.Balance)
                .HasDefaultValue(0);
        });
    }

    [Table("inferus_character_balance")]
    public sealed class InferusCharacterBalance
    {
        /// <summary>
        /// The character (profile) this balance belongs to. Deleting the character cascades.
        /// </summary>
        [Key]
        public int ProfileId { get; set; }

        public Profile Profile { get; set; } = null!;

        /// <summary>
        /// Balance in credits.
        /// </summary>
        public int Balance { get; set; }
    }
}
