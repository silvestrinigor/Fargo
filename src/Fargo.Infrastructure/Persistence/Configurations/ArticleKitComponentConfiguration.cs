using Fargo.Core.Entities.Articles;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fargo.Infrastructure.Persistence.Configurations;

public class ArticleKitComponentConfiguration : IEntityTypeConfiguration<ArticleKitComponent>
{
    public void Configure(EntityTypeBuilder<ArticleKitComponent> builder)
    {
        builder.ToTable("article_kit_components");

        // A kit has one row per component. Keying by the kit alone limited a kit to a single component.
        builder.HasKey(c => new { c.KitArticleGuid, c.FromArticleGuid });

        builder
        .HasOne(c => c.KitArticle)
        .WithMany(k => k.KitComponents)
        .HasForeignKey(c => c.KitArticleGuid)
        .OnDelete(DeleteBehavior.Cascade);

        builder
        .HasOne(c => c.FromArticle)
        .WithMany()
        .HasForeignKey(c => c.FromArticleGuid)
        .OnDelete(DeleteBehavior.Restrict);
    }
}
