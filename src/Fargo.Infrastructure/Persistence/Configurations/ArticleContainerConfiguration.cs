using Fargo.Core.Entities.Articles;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fargo.Infrastructure.Persistence.Configurations;

public class ArticleContainerConfiguration : IEntityTypeConfiguration<ArticleContainer>
{
    public void Configure(EntityTypeBuilder<ArticleContainer> builder)
    {
        builder.ToTable("article_containers");

        builder.HasKey(c => c.ArticleGuid);

        builder.Ignore(c => c.MaxMass);

        builder.Ignore(c => c.MaxVolume);

        builder.HasMass("maxMass", "article_containers");

        builder.HasVolume("maxVolume", "article_containers");

        builder
        .HasOne(c => c.Article)
        .WithOne(a => a.Container)
        .HasForeignKey<ArticleContainer>(c => c.ArticleGuid)
        .OnDelete(DeleteBehavior.Cascade);
    }
}
