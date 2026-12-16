using Microsoft.EntityFrameworkCore;
using kuv_api.Models.Entities;
using kuv_api.Models.Entities.Base;

namespace kuv_api.Data;

/// <summary>
/// Entity Framework Core database context of the application.
/// </summary>
public sealed class KuvDbContext(DbContextOptions<KuvDbContext> options) : DbContext(options)
{
	/// <summary>
	/// Registered users.
	/// </summary>
	public DbSet<User> Users => Set<User>();

	/// <summary>
	/// The signed-in sessions of the users: one refresh token per device.
	/// </summary>
	public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

	/// <summary>
	/// Who follows whom.
	/// </summary>
	public DbSet<Follow> Follows => Set<Follow>();

	/// <summary>
	/// User animations and creations.
	/// </summary>
	public DbSet<Creation> Creations => Set<Creation>();

	/// <summary>
	/// The library of objects: the objects of the creations, and the common ones.
	/// </summary>
	public DbSet<LibraryObject> LibraryObjects => Set<LibraryObject>();

	/// <summary>
	/// The library of backgrounds: the backgrounds of the creations, and the common ones.
	/// </summary>
	public DbSet<LibraryBackground> LibraryBackgrounds => Set<LibraryBackground>();

	/// <summary>
	/// Comments and replies on creations.
	/// </summary>
	public DbSet<Comment> Comments => Set<Comment>();

	/// <summary>
	/// Likes on comments.
	/// </summary>
	public DbSet<CommentLike> CommentLikes => Set<CommentLike>();

	/// <summary>
	/// Likes on creations.
	/// </summary>
	public DbSet<CreationLike> CreationLikes => Set<CreationLike>();

	/// <summary>
	/// Moderation reports on animations, users, and comments.
	/// </summary>
	public DbSet<Report> Reports => Set<Report>();

	/// <summary>
	/// User notifications for social activity, milestones, moderation, and cube-chat.
	/// </summary>
	public DbSet<Notification> Notifications => Set<Notification>();

	/// <summary>
	/// Saves the changes, stamping the creation and update times first.
	/// </summary>
	/// <returns>
	/// The number of rows written.
	/// </returns>
	public override int SaveChanges(bool acceptAllChangesOnSuccess)
	{
		StampTimes();

		return base.SaveChanges(acceptAllChangesOnSuccess);
	}

	/// <summary>
	/// Saves the changes, stamping the creation and update times first.
	/// </summary>
	/// <returns>
	/// The number of rows written.
	/// </returns>
	public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
	{
		StampTimes();

		return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
	}

	/// <summary>
	/// Sets CreatedAt on the entities about to be inserted and UpdatedAt on the ones about to be inserted or changed.
	/// </summary>
	private void StampTimes()
	{
		var now = DateTime.UtcNow;

		foreach (var entry in ChangeTracker.Entries())
		{
			if (entry.State == EntityState.Added && entry.Entity is ICreatedAt created)
			{
				created.CreatedAt = now;
			}

			if (entry.State is EntityState.Added or EntityState.Modified && entry.Entity is IUpdatedAt updated)
			{
				updated.UpdatedAt = now;
			}
		}
	}

	/// <summary>
	/// Sets up the Google id of the users and the key and relations of the follows, creations, library objects and backgrounds, comments, likes, and reports.
	/// </summary>
	/// <param name="modelBuilder">
	/// Builder of the model.
	/// </param>
	protected override void OnModelCreating(ModelBuilder modelBuilder)
	{
		// Two users can never share a Google account (accounts without one all hold null, which a unique index allows)
		modelBuilder.Entity<User>(entity => entity.HasIndex(user => user.GoogleId).IsUnique());

		modelBuilder.Entity<RefreshToken>(entity =>
		{
			entity.HasIndex(token => token.TokenHash).IsUnique();
			entity.HasIndex(token => token.UserId);
			entity.HasOne(token => token.User).WithMany().HasForeignKey(token => token.UserId).OnDelete(DeleteBehavior.Cascade);
		});

		modelBuilder.Entity<Follow>(entity =>
		{
			entity.HasKey(follow => new { follow.FollowerId, follow.FollowedId });
			entity.HasIndex(follow => follow.FollowedId);
			entity.HasOne(follow => follow.Follower).WithMany().HasForeignKey(follow => follow.FollowerId).OnDelete(DeleteBehavior.Cascade);
			entity.HasOne(follow => follow.Followed).WithMany().HasForeignKey(follow => follow.FollowedId).OnDelete(DeleteBehavior.Cascade);
			entity.ToTable(table => table.HasCheckConstraint("CK_Follows_NotSelf", "\"FollowerId\" <> \"FollowedId\""));
		});

		modelBuilder.Entity<Creation>(entity =>
		{
			entity.HasIndex(creation => creation.UserId);
			entity.HasOne(creation => creation.User).WithMany().HasForeignKey(creation => creation.UserId).OnDelete(DeleteBehavior.Cascade);
		});

		// An object is once in the library of its creation; deleting the creation deletes its objects
		modelBuilder.Entity<LibraryObject>(entity =>
		{
			entity.HasIndex(libraryObject => new { libraryObject.CreationId, libraryObject.ObjectId }).IsUnique();
			entity.HasOne(libraryObject => libraryObject.Creation).WithMany().HasForeignKey(libraryObject => libraryObject.CreationId).OnDelete(DeleteBehavior.Cascade);
			entity.Property(libraryObject => libraryObject.ObjectId).HasMaxLength(64);
			entity.Property(libraryObject => libraryObject.Name).HasMaxLength(64);
			entity.Property(libraryObject => libraryObject.Drawing).HasColumnType("jsonb");
		});

		// The same for the backgrounds
		modelBuilder.Entity<LibraryBackground>(entity =>
		{
			entity.HasIndex(libraryBackground => new { libraryBackground.CreationId, libraryBackground.BackgroundId }).IsUnique();
			entity.HasOne(libraryBackground => libraryBackground.Creation).WithMany().HasForeignKey(libraryBackground => libraryBackground.CreationId).OnDelete(DeleteBehavior.Cascade);
			entity.Property(libraryBackground => libraryBackground.BackgroundId).HasMaxLength(64);
			entity.Property(libraryBackground => libraryBackground.Name).HasMaxLength(64);
			entity.Property(libraryBackground => libraryBackground.Drawing).HasColumnType("jsonb");
		});

		modelBuilder.Entity<Comment>(entity =>
		{
			entity.HasIndex(comment => comment.CreationId);
			entity.HasIndex(comment => comment.ParentCommentId);
			entity.HasOne(comment => comment.Creation).WithMany().HasForeignKey(comment => comment.CreationId).OnDelete(DeleteBehavior.Cascade);
			entity.HasOne(comment => comment.User).WithMany().HasForeignKey(comment => comment.UserId).OnDelete(DeleteBehavior.Cascade);
			entity.HasOne(comment => comment.ParentComment).WithMany().HasForeignKey(comment => comment.ParentCommentId).OnDelete(DeleteBehavior.Cascade);
		});

		modelBuilder.Entity<CommentLike>(entity =>
		{
			entity.HasKey(like => new { like.CommentId, like.UserId });
			entity.HasIndex(like => like.UserId);
			entity.HasOne(like => like.Comment).WithMany().HasForeignKey(like => like.CommentId).OnDelete(DeleteBehavior.Cascade);
			entity.HasOne(like => like.User).WithMany().HasForeignKey(like => like.UserId).OnDelete(DeleteBehavior.Cascade);
		});

		// The index on the creation and the time serves the counts per creation, and later the most liked of a period
		modelBuilder.Entity<CreationLike>(entity =>
		{
			entity.HasKey(like => new { like.CreationId, like.UserId });
			entity.HasIndex(like => like.UserId);
			entity.HasIndex(like => new { like.CreationId, like.CreatedAt });
			entity.HasOne(like => like.Creation).WithMany().HasForeignKey(like => like.CreationId).OnDelete(DeleteBehavior.Cascade);
			entity.HasOne(like => like.User).WithMany().HasForeignKey(like => like.UserId).OnDelete(DeleteBehavior.Cascade);
		});

		modelBuilder.Entity<Report>(entity =>
		{
			entity.HasIndex(report => new { report.TargetType, report.TargetId });
			entity.HasIndex(report => new { report.ReportingUserId, report.TargetType, report.TargetId });
			entity.HasOne(report => report.ReportingUser).WithMany().HasForeignKey(report => report.ReportingUserId).OnDelete(DeleteBehavior.Cascade);
			entity.HasOne(report => report.ReportedUser).WithMany().HasForeignKey(report => report.ReportedUserId).OnDelete(DeleteBehavior.Cascade);
			entity.ToTable(table => table.HasCheckConstraint("CK_Reports_NotSelf", "\"ReportingUserId\" <> \"ReportedUserId\""));
		});

		modelBuilder.Entity<Notification>(entity =>
		{
			entity.HasIndex(notification => new { notification.UserId, notification.IsRead, notification.CreatedAt });
			entity.HasOne(notification => notification.User).WithMany().HasForeignKey(notification => notification.UserId).OnDelete(DeleteBehavior.Cascade);
			entity.HasOne(notification => notification.Actor).WithMany().HasForeignKey(notification => notification.ActorId).OnDelete(DeleteBehavior.SetNull);
		});
	}
}
