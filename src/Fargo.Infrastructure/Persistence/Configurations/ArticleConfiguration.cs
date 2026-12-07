using Fargo.Core.Entities.Articles;
using Fargo.Core.Informations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fargo.Infrastructure.Persistence.Configurations;

public class ArticleConfiguration : IEntityTypeConfiguration<Article>
{
    public void Configure(EntityTypeBuilder<Article> builder)
    {
        builder.ToTable("articles", table => table.HasCheckConstraint(
            "ck_articles_unit_value_score",
            $"unit_value_score IS NULL OR unit_value_score BETWEEN {UnitValueScore.MinValue} AND {UnitValueScore.MaxValue}"));

        // The default only fills the column for rows that exist when it is added. ValueGeneratedNever makes EF send
        // false explicitly instead of replacing it with the default.
        builder.Ignore(a => a.Mass);

        builder.HasMass("mass", "articles");

        builder.HasIndex(a => a.ExternalId).IsUnique().HasFilter("external_id IS NOT NULL");

        builder.Property(a => a.IsActive)
            .HasDefaultValue(true)
            .ValueGeneratedNever();
    }
}
