using CardExchange.Core.Entities;
using Microsoft.EntityFrameworkCore;

namespace CardExchange.Infrastructure.Data
{
    public class ApplicationDbContext : DbContext
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options)
        {
        }

        // DbSets esistenti
        public DbSet<User> Users { get; set; }
        public DbSet<UserLocation> UserLocations { get; set; }
        public DbSet<Game> Games { get; set; }
        public DbSet<CardSet> CardSets { get; set; }
        public DbSet<CardInfo> CardInfos { get; set; }
        public DbSet<Card> Cards { get; set; }
        public DbSet<WishlistItem> WishlistItems { get; set; }
      public DbSet<CardPhoto> CardPhotos { get; set; }
        public DbSet<TradeOffer> TradeOffers { get; set; }
        public DbSet<Role> Roles { get; set; }
        public DbSet<Permission> Permissions { get; set; }
        public DbSet<UserRole> UserRoles { get; set; }
        public DbSet<RolePermission> RolePermissions { get; set; }

        // Nuovi DbSets - Freemium & Features
        public DbSet<SubscriptionPlan> SubscriptionPlans { get; set; }
        public DbSet<UserSubscription> UserSubscriptions { get; set; }
        public DbSet<Conversation> Conversations { get; set; }
        public DbSet<Message> Messages { get; set; }
        public DbSet<Notification> Notifications { get; set; }
        public DbSet<NotificationPreference> NotificationPreferences { get; set; }
        public DbSet<TradeOfferItem> TradeOfferItems { get; set; }
        public DbSet<TradeReview> TradeReviews { get; set; }
        public DbSet<UserBlock> UserBlocks { get; set; }
        public DbSet<Follow> Follows { get; set; }
        public DbSet<StoreAttribution> StoreAttributions { get; set; }
        public DbSet<ErrorGroup> ErrorGroups { get; set; }
        public DbSet<StoreActivity> StoreActivities { get; set; }
        public DbSet<StoreMonthlyReport> StoreMonthlyReports { get; set; }
        public DbSet<UserActiveDay> UserActiveDays { get; set; }
        public DbSet<StoreDemandSnapshot> StoreDemandSnapshots { get; set; }
        public DbSet<Reservation> Reservations { get; set; }
        public DbSet<StoreCardRequest> StoreCardRequests { get; set; }
        public DbSet<PlayTable> PlayTables { get; set; }
        public DbSet<TableBooking> TableBookings { get; set; }
        public DbSet<TableBookingSeat> TableBookingSeats { get; set; }
        public DbSet<TraderOfferCode> TraderOfferCodes { get; set; }
        public DbSet<CatalogSyncRun> CatalogSyncRuns { get; set; }
        public DbSet<CardImageFingerprint> CardImageFingerprints { get; set; }
        public DbSet<Promotion> Promotions { get; set; }
        public DbSet<SellerShowcase> SellerShowcases { get; set; }
        public DbSet<SponsoredSlot> SponsoredSlots { get; set; }
        public DbSet<EventPackage> EventPackages { get; set; }
        public DbSet<SafetyFlag> SafetyFlags { get; set; }
        public DbSet<AdminAuditEntry> AdminAuditEntries { get; set; }
        public DbSet<EventExhibitor> EventExhibitors { get; set; }
        public DbSet<SlotImpression> SlotImpressions { get; set; }
        public DbSet<Sponsor> Sponsors { get; set; }
        public DbSet<Sponsorship> Sponsorships { get; set; }
        public DbSet<ShowcaseVisit> ShowcaseVisits { get; set; }
        public DbSet<ShowcaseDailyStat> ShowcaseDailyStats { get; set; }
        public DbSet<FeatureUsage> FeatureUsages { get; set; }
        public DbSet<StoreTipSent> StoreTipsSent { get; set; }
        public DbSet<PromotionDelivery> PromotionDeliveries { get; set; }
        public DbSet<PromotionReport> PromotionReports { get; set; }
        public DbSet<LoyaltyProgram> LoyaltyPrograms { get; set; }
        public DbSet<LoyaltyCard> LoyaltyCards { get; set; }
        public DbSet<LoyaltyStamp> LoyaltyStamps { get; set; }
        public DbSet<StoreBuyOrder> StoreBuyOrders { get; set; }
        public DbSet<StoreBuyOffer> StoreBuyOffers { get; set; }
        public DbSet<StoreBuyAlert> StoreBuyAlerts { get; set; }
        public DbSet<PendingWishlistAlert> PendingWishlistAlerts { get; set; }
        public DbSet<Purchase> Purchases { get; set; }
        public DbSet<StoreCommission> StoreCommissions { get; set; }
        public DbSet<StorePayout> StorePayouts { get; set; }
        public DbSet<PromotionCreditEntry> PromotionCreditEntries { get; set; }
        public DbSet<StoreStockAlert> StoreStockAlerts { get; set; }
        public DbSet<CatalogStatus> CatalogStatuses { get; set; }
        public DbSet<LocationBroadcast> LocationBroadcasts { get; set; }
        public DbSet<TradeOfferStoreItem> TradeOfferStoreItems { get; set; }
        public DbSet<TradeOutcomeReport> TradeOutcomeReports { get; set; }
        public DbSet<LegalText> LegalTexts { get; set; }
        public DbSet<UserReport> UserReports { get; set; }
        public DbSet<TradeMeetup> TradeMeetups { get; set; }
        public DbSet<PushSubscription> PushSubscriptions { get; set; }
        public DbSet<Store> Stores { get; set; }
        public DbSet<ProcessedWebhookEvent> ProcessedWebhookEvents { get; set; }
        public DbSet<SavedSearch> SavedSearches { get; set; }

        public DbSet<FavoriteCard> FavoriteCards { get; set; }

        // DbSets - Eventi & Price Tracking
        public DbSet<Event> Events { get; set; }
        public DbSet<EventParticipant> EventParticipants { get; set; }
        public DbSet<PriceHistory> PriceHistories { get; set; }
        public DbSet<PriceAlert> PriceAlerts { get; set; }

        // DbSets - Configurazione
        public DbSet<AppConfig> AppConfigs { get; set; }
        public DbSet<AppConfigKey> AppConfigKeys { get; set; }

        /// <summary>
        /// Tutte le date sono salvate in UTC: in lettura il database restituisce DateTimeKind.Unspecified e la
        /// serializzazione JSON ometterebbe la "Z", facendo interpretare l'orario come locale nel browser.
        /// </summary>
        protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
        {
            configurationBuilder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
            configurationBuilder.Properties<DateTime?>().HaveConversion<NullableUtcDateTimeConverter>();
        }

        private sealed class UtcDateTimeConverter : Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<DateTime, DateTime>
        {
            public UtcDateTimeConverter() : base(
                v => v.Kind == DateTimeKind.Local ? v.ToUniversalTime() : v,
                v => DateTime.SpecifyKind(v, DateTimeKind.Utc)) { }
        }

        private sealed class NullableUtcDateTimeConverter : Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<DateTime?, DateTime?>
        {
            public NullableUtcDateTimeConverter() : base(
                v => v.HasValue && v.Value.Kind == DateTimeKind.Local ? v.Value.ToUniversalTime() : v,
                v => v.HasValue ? DateTime.SpecifyKind(v.Value, DateTimeKind.Utc) : v) { }
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            var isSqlite = Database.ProviderName == "Microsoft.EntityFrameworkCore.Sqlite";

            // ============================================================
            // User
            // ============================================================
            modelBuilder.Entity<User>(entity =>
            {
                entity.HasIndex(u => u.Email).IsUnique();
                entity.HasIndex(u => u.Username).IsUnique();
                entity.HasIndex(u => u.ReferralCode).IsUnique();
                entity.HasIndex(u => u.ReferredByUserId);
                entity.Property(u => u.Email).IsRequired().HasMaxLength(256);
                entity.Property(u => u.Username).IsRequired().HasMaxLength(50);
                entity.Property(u => u.ReputationScore).HasPrecision(3, 2);
                // I negozi si cancellano solo in modo logico: niente cascata (eviterebbe cicli con il proprietario)
                entity.HasOne(u => u.HomeStore).WithMany().HasForeignKey(u => u.HomeStoreId).OnDelete(DeleteBehavior.NoAction);
                entity.HasIndex(u => u.HomeStoreId);
                entity.HasIndex(u => u.GoogleSubject).IsUnique().HasFilter("[GoogleSubject] IS NOT NULL");
            });

            // ============================================================
            // UserLocation
            // ============================================================
            modelBuilder.Entity<UserLocation>(entity =>
            {
                entity.HasIndex(ul => ul.UserId).IsUnique();
                // Prefiltro geografico (rettangolo attorno al raggio)
                entity.HasIndex(ul => new { ul.Latitude, ul.Longitude });

                entity.Property(ul => ul.Latitude)
                      .HasPrecision(10, 8);
                entity.Property(ul => ul.Longitude)
                      .HasPrecision(11, 8);

                entity.HasOne(ul => ul.User)
                      .WithOne(u => u.Location)
                      .HasForeignKey<UserLocation>(ul => ul.UserId)
                      .OnDelete(DeleteBehavior.Cascade);
            });

            // ============================================================
            // Game
            // ============================================================
            modelBuilder.Entity<Game>(entity =>
            {
                entity.HasIndex(g => g.Name).IsUnique();
            });

            // ============================================================
            // CardSet
            // ============================================================
            modelBuilder.Entity<CardSet>(entity =>
            {
                entity.HasIndex(cs => new { cs.GameId, cs.Code }).IsUnique();
                var scryfallIdIdx = entity.HasIndex(cs => cs.ScryfallId).IsUnique();
                if (!isSqlite) scryfallIdIdx.HasFilter("[ScryfallId] IS NOT NULL");
                var pokemonIdIdx = entity.HasIndex(cs => cs.PokemonTcgId).IsUnique();
                if (!isSqlite) pokemonIdIdx.HasFilter("[PokemonTcgId] IS NOT NULL");
                var yugiohSetIdx = entity.HasIndex(cs => cs.YuGiOhSetCode).IsUnique();
                if (!isSqlite) yugiohSetIdx.HasFilter("[YuGiOhSetCode] IS NOT NULL");
                entity.HasOne(cs => cs.Game)
                      .WithMany(g => g.CardSets)
                      .HasForeignKey(cs => cs.GameId)
                      .OnDelete(DeleteBehavior.Cascade);
            });

            // ============================================================
            // CardInfo
            // ============================================================
            modelBuilder.Entity<CardInfo>(entity =>
            {
                entity.HasIndex(ci => new { ci.CardSetId, ci.Name });
                var ciScryfallIdx = entity.HasIndex(ci => ci.ScryfallId).IsUnique();
                if (!isSqlite) ciScryfallIdx.HasFilter("[ScryfallId] IS NOT NULL");
                entity.HasIndex(ci => ci.OracleId);
                var ciPokemonIdx = entity.HasIndex(ci => ci.PokemonTcgId).IsUnique();
                if (!isSqlite) ciPokemonIdx.HasFilter("[PokemonTcgId] IS NOT NULL");
                var ciYuGiOhIdx = entity.HasIndex(ci => ci.YuGiOhId).IsUnique();
                if (!isSqlite) ciYuGiOhIdx.HasFilter("[YuGiOhId] IS NOT NULL");
                var ciOnePieceIdx = entity.HasIndex(ci => ci.OnePieceTcgId).IsUnique();
                if (!isSqlite) ciOnePieceIdx.HasFilter("[OnePieceTcgId] IS NOT NULL");
                var ciCatalogIdx = entity.HasIndex(ci => new { ci.CatalogSource, ci.ExternalId }).IsUnique();
                if (!isSqlite) ciCatalogIdx.HasFilter("[CatalogSource] IS NOT NULL AND [ExternalId] IS NOT NULL");
                entity.Property(ci => ci.Cmc).HasPrecision(5, 2);
                entity.Property(ci => ci.PriceUsd).HasPrecision(10, 2);
                entity.Property(ci => ci.PriceUsdFoil).HasPrecision(10, 2);
                entity.Property(ci => ci.PriceEur).HasPrecision(10, 2);
                entity.Property(ci => ci.PriceEurFoil).HasPrecision(10, 2);
                entity.Property(ci => ci.PriceTcgNormal).HasPrecision(10, 2);
                entity.Property(ci => ci.PriceTcgHolofoil).HasPrecision(10, 2);
                entity.Property(ci => ci.PriceTcgReverseHolofoil).HasPrecision(10, 2);
                entity.Property(ci => ci.PriceCardmarketAvg).HasPrecision(10, 2);
                entity.Property(ci => ci.PriceCardmarketTrend).HasPrecision(10, 2);
                entity.Property(ci => ci.PriceYuGiOhTcgPlayer).HasPrecision(10, 2);
                entity.Property(ci => ci.PriceYuGiOhCardmarket).HasPrecision(10, 2);
                entity.Property(ci => ci.PriceYuGiOhEbay).HasPrecision(10, 2);
                entity.Property(ci => ci.PriceYuGiOhAmazon).HasPrecision(10, 2);
                entity.Property(ci => ci.PriceYuGiOhCoolstuffinc).HasPrecision(10, 2);
                entity.HasOne(ci => ci.CardSet)
                      .WithMany(cs => cs.CardInfos)
                      .HasForeignKey(ci => ci.CardSetId)
                      .OnDelete(DeleteBehavior.Cascade);
            });

            // ============================================================
            // Card
            // ============================================================
            modelBuilder.Entity<Card>(entity =>
            {
                entity.HasIndex(c => new { c.UserId, c.CardInfoId });
                // Matchmaking e ricerca: chi ha in scambio una certa carta
                entity.HasIndex(c => new { c.CardInfoId, c.IsAvailableForTrade });

                entity.Property(c => c.EstimatedValue)
                      .HasPrecision(10, 2);

                entity.HasOne(c => c.User)
                      .WithMany(u => u.Cards)
                      .HasForeignKey(c => c.UserId)
                      .OnDelete(DeleteBehavior.Cascade);
                entity.HasOne(c => c.CardInfo)
                      .WithMany(ci => ci.Cards)
                      .HasForeignKey(c => c.CardInfoId)
                      .OnDelete(DeleteBehavior.Restrict);
            });

            // ============================================================
            // CardPhoto
            // ============================================================
            modelBuilder.Entity<CardPhoto>(entity =>
            {
                entity.HasIndex(cp => cp.CardId);
                entity.HasIndex(cp => cp.UploadedByUserId);

                entity.Property(cp => cp.ContentType)
                      .IsRequired()
                      .HasMaxLength(100);

                entity.HasOne(cp => cp.Card)
                      .WithMany(c => c.Photos)
                      .HasForeignKey(cp => cp.CardId)
                      .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne(cp => cp.UploadedByUser)
                      .WithMany()
                      .HasForeignKey(cp => cp.UploadedByUserId)
                      .OnDelete(DeleteBehavior.Restrict);
            });

            // ============================================================
            // WishlistItem
            // ============================================================
            modelBuilder.Entity<WishlistItem>(entity =>
            {
                entity.HasIndex(wi => new { wi.UserId, wi.CardInfoId }).IsUnique();
                // Matchmaking: chi cerca una certa carta
                entity.HasIndex(wi => wi.CardInfoId);

                entity.Property(wi => wi.MaxPrice)
                      .HasPrecision(10, 2);

                entity.HasOne(wi => wi.User)
                      .WithMany(u => u.WishlistItems)
                      .HasForeignKey(wi => wi.UserId)
                      .OnDelete(DeleteBehavior.Cascade);
                entity.HasOne(wi => wi.CardInfo)
                      .WithMany(ci => ci.WishlistItems)
                      .HasForeignKey(wi => wi.CardInfoId)
                      .OnDelete(DeleteBehavior.Restrict);
            });

            // ============================================================
            // TradeOffer
            // ============================================================
            modelBuilder.Entity<TradeOffer>(entity =>
            {
                entity.HasOne(to => to.Sender)
                      .WithMany(u => u.SentOffers)
                      .HasForeignKey(to => to.SenderId)
                      .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(to => to.Receiver)
                      .WithMany(u => u.ReceivedOffers)
                      .HasForeignKey(to => to.ReceiverId)
                      .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(to => to.ParentOffer)
                      .WithMany()
                      .HasForeignKey(to => to.ParentOfferId)
                      .OnDelete(DeleteBehavior.Restrict);

                if (!isSqlite)
                    entity.HasCheckConstraint("CK_TradeOffer_DifferentUsers", "[SenderId] != [ReceiverId]");
            });

            // ============================================================
            // TradeOfferItem (NUOVO - link carte a offerte)
            // ============================================================
            modelBuilder.Entity<TradeOfferItem>(entity =>
            {
                entity.HasIndex(toi => new { toi.TradeOfferId, toi.CardId, toi.Side }).IsUnique();

                entity.HasOne(toi => toi.TradeOffer)
                      .WithMany(to => to.Items)
                      .HasForeignKey(toi => toi.TradeOfferId)
                      .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne(toi => toi.Card)
                      .WithMany()
                      .HasForeignKey(toi => toi.CardId)
                      .OnDelete(DeleteBehavior.Restrict);
            });

            // ============================================================
            // Blocchi tra utenti: una sola riga per coppia, nessuna cancellazione a cascata dagli utenti
            modelBuilder.Entity<UserBlock>(entity =>
            {
                entity.HasIndex(b => new { b.BlockerId, b.BlockedUserId }).IsUnique();
                entity.HasIndex(b => b.BlockedUserId);
                entity.HasOne(b => b.Blocker).WithMany().HasForeignKey(b => b.BlockerId).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(b => b.BlockedUser).WithMany().HasForeignKey(b => b.BlockedUserId).OnDelete(DeleteBehavior.Restrict);
            });

            // Chi segue chi: un utente oppure un negozio, mai entrambi né nessuno
            modelBuilder.Entity<Follow>(entity =>
            {
                entity.HasIndex(f => new { f.FollowerId, f.FollowedUserId }).IsUnique().HasFilter("[FollowedUserId] IS NOT NULL");
                entity.HasIndex(f => new { f.FollowerId, f.FollowedStoreId }).IsUnique().HasFilter("[FollowedStoreId] IS NOT NULL");
                entity.HasIndex(f => f.FollowedUserId);
                entity.HasIndex(f => f.FollowedStoreId);
                entity.ToTable(t => t.HasCheckConstraint("CK_Follow_OneTarget",
                    "([FollowedUserId] IS NULL AND [FollowedStoreId] IS NOT NULL) OR ([FollowedUserId] IS NOT NULL AND [FollowedStoreId] IS NULL)"));
                entity.HasOne(f => f.Follower).WithMany().HasForeignKey(f => f.FollowerId).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(f => f.FollowedUser).WithMany().HasForeignKey(f => f.FollowedUserId).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(f => f.FollowedStore).WithMany().HasForeignKey(f => f.FollowedStoreId).OnDelete(DeleteBehavior.Restrict);
            });

            // Monitoraggio
            modelBuilder.Entity<ErrorGroup>(entity =>
            {
                entity.HasIndex(e => e.Fingerprint).IsUnique();
                entity.HasIndex(e => new { e.IsResolved, e.LastSeenAt });
            });
            modelBuilder.Entity<CatalogStatus>().HasIndex(c => c.Key).IsUnique();

            modelBuilder.Entity<StoreCommission>(entity =>
            {
                entity.HasIndex(c => c.PaymentReference).IsUnique();
                entity.HasIndex(c => c.PaymentIntentId);
                entity.HasIndex(c => new { c.StoreId, c.Status });
                entity.Property(c => c.GrossEur).HasPrecision(10, 2);
                entity.Property(c => c.AmountEur).HasPrecision(10, 2);
                entity.Property(c => c.Rate).HasPrecision(5, 4);
                entity.Property(c => c.PaymentReference).HasMaxLength(255);
                entity.Property(c => c.PaymentIntentId).HasMaxLength(255);
                entity.HasOne<Store>().WithMany().HasForeignKey(c => c.StoreId).OnDelete(DeleteBehavior.Restrict);
            });
            modelBuilder.Entity<StorePayout>(entity =>
            {
                entity.HasIndex(p => new { p.StoreId, p.PeriodMonth });
                entity.Property(p => p.AmountEur).HasPrecision(10, 2);
                entity.Property(p => p.Reference).HasMaxLength(255);
                entity.HasOne<Store>().WithMany().HasForeignKey(p => p.StoreId).OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<Purchase>(entity =>
            {
                entity.HasIndex(p => p.StripeSessionId);
                entity.HasIndex(p => p.StripePaymentIntentId);
                entity.HasIndex(p => new { p.UserId, p.Status });
                entity.Property(p => p.AmountEur).HasPrecision(10, 2);
                entity.Property(p => p.ProductCode).HasMaxLength(40);
                entity.Property(p => p.StripeSessionId).HasMaxLength(255);
                entity.Property(p => p.StripePaymentIntentId).HasMaxLength(255);
                entity.Property(p => p.InvoiceNumber).HasMaxLength(100);
                entity.HasOne(p => p.User).WithMany().HasForeignKey(p => p.UserId).OnDelete(DeleteBehavior.Restrict);
            });
            modelBuilder.Entity<PromotionCreditEntry>(entity =>
            {
                entity.HasIndex(e => e.UserId);
                entity.Property(e => e.Reason).HasMaxLength(200);
                entity.HasOne<User>().WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<PendingWishlistAlert>(entity =>
            {
                entity.HasIndex(a => new { a.SentAt, a.UserId });
                entity.HasIndex(a => new { a.UserId, a.CardId }).IsUnique();
                entity.HasOne<User>().WithMany().HasForeignKey(a => a.UserId).OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<StoreBuyOrder>(entity =>
            {
                entity.HasIndex(o => new { o.StoreId, o.IsActive });
                entity.HasIndex(o => new { o.CardInfoId, o.IsActive });
                entity.Property(o => o.PriceCashEur).HasPrecision(10, 2);
                entity.Property(o => o.PriceCreditEur).HasPrecision(10, 2);
                entity.Property(o => o.Language).HasMaxLength(8);
                entity.HasOne(o => o.Store).WithMany().HasForeignKey(o => o.StoreId).OnDelete(DeleteBehavior.Cascade);
                entity.HasOne(o => o.CardInfo).WithMany().HasForeignKey(o => o.CardInfoId).OnDelete(DeleteBehavior.Restrict);
            });
            modelBuilder.Entity<StoreBuyOffer>(entity =>
            {
                entity.HasIndex(o => new { o.BuyOrderId, o.Status });
                entity.HasIndex(o => new { o.UserId, o.Status });
                entity.Property(o => o.StoreNote).HasMaxLength(300);
                entity.HasOne(o => o.BuyOrder).WithMany().HasForeignKey(o => o.BuyOrderId).OnDelete(DeleteBehavior.Cascade);
                entity.HasOne(o => o.User).WithMany().HasForeignKey(o => o.UserId).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(o => o.Card).WithMany().HasForeignKey(o => o.CardId).OnDelete(DeleteBehavior.Restrict);
            });
            modelBuilder.Entity<StoreBuyAlert>(entity =>
            {
                entity.HasIndex(a => new { a.StoreId, a.UserId, a.SentAt });
                entity.HasOne<User>().WithMany().HasForeignKey(a => a.UserId).OnDelete(DeleteBehavior.Cascade);
            });

            // "Avvisami quando arriva"
            modelBuilder.Entity<StoreCardRequest>(entity =>
            {
                entity.HasIndex(r => new { r.StoreId, r.CardInfoId });
                entity.HasIndex(r => new { r.UserId, r.StoreId });
                entity.HasIndex(r => new { r.NotifiedAt, r.CancelledAt, r.ExpiresAt });
                entity.HasOne(r => r.Store).WithMany().HasForeignKey(r => r.StoreId).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(r => r.User).WithMany().HasForeignKey(r => r.UserId).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(r => r.CardInfo).WithMany().HasForeignKey(r => r.CardInfoId).OnDelete(DeleteBehavior.Restrict);
            });

            // Tavoli da gioco
            modelBuilder.Entity<PlayTable>(entity =>
            {
                entity.Property(t => t.Name).HasMaxLength(40).IsRequired();
                entity.HasIndex(t => new { t.StoreId, t.IsActive });
                entity.HasOne(t => t.Store).WithMany().HasForeignKey(t => t.StoreId).OnDelete(DeleteBehavior.Restrict);
            });
            modelBuilder.Entity<TableBooking>(entity =>
            {
                entity.Property(b => b.Format).HasMaxLength(60);
                entity.HasIndex(b => new { b.StoreId, b.StartsAt });
                entity.HasIndex(b => new { b.TableId, b.Status, b.StartsAt });
                entity.HasIndex(b => new { b.HostId, b.Status });
                entity.HasOne(b => b.Store).WithMany().HasForeignKey(b => b.StoreId).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(b => b.Table).WithMany().HasForeignKey(b => b.TableId).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(b => b.Host).WithMany().HasForeignKey(b => b.HostId).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(b => b.Game).WithMany().HasForeignKey(b => b.GameId).OnDelete(DeleteBehavior.Restrict);
            });
            modelBuilder.Entity<TableBookingSeat>(entity =>
            {
                entity.HasIndex(s => new { s.BookingId, s.Status });
                entity.HasIndex(s => new { s.UserId, s.Status });
                entity.HasIndex(s => new { s.Status, s.CreatedAt });
                entity.HasOne(s => s.Booking).WithMany(b => b.Seats).HasForeignKey(s => s.BookingId).OnDelete(DeleteBehavior.Cascade);
                entity.HasOne(s => s.User).WithMany().HasForeignKey(s => s.UserId).OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<Reservation>(entity =>
            {
                entity.HasIndex(r => new { r.StoreId, r.Status });
                entity.HasIndex(r => new { r.UserId, r.Status });
                entity.HasIndex(r => new { r.Status, r.ExpiresAt });
                entity.Property(r => r.PriceEur).HasPrecision(10, 2);
                entity.Property(r => r.OriginalPriceEur).HasPrecision(10, 2);
                entity.Property(r => r.ReferencePriceEur).HasPrecision(10, 2);
                entity.Property(r => r.PickupCode).HasMaxLength(8);
                entity.HasOne(r => r.Store).WithMany().HasForeignKey(r => r.StoreId).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(r => r.Card).WithMany().HasForeignKey(r => r.CardId).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(r => r.User).WithMany().HasForeignKey(r => r.UserId).OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<CatalogSyncRun>(entity =>
            {
                entity.HasIndex(r => new { r.GameKey, r.Succeeded, r.FinishedAt });
                entity.Property(r => r.GameKey).HasMaxLength(20);
                entity.Property(r => r.Error).HasMaxLength(1000);
            });

            modelBuilder.Entity<TraderOfferCode>(entity =>
            {
                entity.HasIndex(c => new { c.StoreId, c.Code }).IsUnique();
                entity.HasIndex(c => new { c.TradeMeetupId, c.UserId }).IsUnique();
                entity.HasIndex(c => new { c.StoreId, c.RedeemedAt });
                entity.Property(c => c.Code).HasMaxLength(8);
                entity.Property(c => c.OfferText).HasMaxLength(120);
                entity.Property(c => c.AmountEur).HasPrecision(10, 2);
                entity.HasOne(c => c.Store).WithMany().HasForeignKey(c => c.StoreId).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(c => c.User).WithMany().HasForeignKey(c => c.UserId).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(c => c.TradeMeetup).WithMany().HasForeignKey(c => c.TradeMeetupId).OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<AdminAuditEntry>(entity =>
            {
                entity.HasIndex(a => new { a.TargetUserId, a.CreatedAt });
                entity.Property(a => a.Action).HasMaxLength(40);
                entity.Property(a => a.Detail).HasMaxLength(200);
                entity.Property(a => a.Note).HasMaxLength(500);
            });
            modelBuilder.Entity<SafetyFlag>(entity =>
            {
                entity.HasIndex(f => new { f.Status, f.CreatedAt });
                entity.HasIndex(f => new { f.SenderId, f.CreatedAt });
                entity.Property(f => f.Excerpt).HasMaxLength(300);
                entity.Property(f => f.ReviewNote).HasMaxLength(500);
                entity.HasOne(f => f.Sender).WithMany().HasForeignKey(f => f.SenderId).OnDelete(DeleteBehavior.Restrict);
            });
            modelBuilder.Entity<EventPackage>(entity =>
            {
                entity.HasIndex(p => p.EventId).IsUnique();
                entity.Property(p => p.FloorPlanImageUrl).HasMaxLength(300);
                entity.HasOne(p => p.Event).WithMany().HasForeignKey(p => p.EventId).OnDelete(DeleteBehavior.Cascade);
            });
            modelBuilder.Entity<EventExhibitor>(entity =>
            {
                entity.HasIndex(x => x.InviteToken).IsUnique();
                entity.HasIndex(x => new { x.EventId, x.UserId });
                entity.Property(x => x.Name).HasMaxLength(80);
                entity.Property(x => x.BoothCode).HasMaxLength(40);
                entity.Property(x => x.Description).HasMaxLength(200);
                entity.Property(x => x.InviteToken).HasMaxLength(40);
                entity.HasOne(x => x.Event).WithMany().HasForeignKey(x => x.EventId).OnDelete(DeleteBehavior.Cascade);
                entity.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(x => x.Store).WithMany().HasForeignKey(x => x.StoreId).OnDelete(DeleteBehavior.Restrict);
            });
            modelBuilder.Entity<SponsoredSlot>(entity =>
            {
                entity.HasIndex(s => new { s.Placement, s.IsActive, s.EndsAt });
                entity.Property(s => s.Title).HasMaxLength(80);
                entity.Property(s => s.Body).HasMaxLength(200);
                entity.Property(s => s.ImageUrl).HasMaxLength(300);
                entity.Property(s => s.TargetUrl).HasMaxLength(200);
                entity.Property(s => s.City).HasMaxLength(100);
                entity.Property(s => s.Latitude).HasPrecision(9, 6);
                entity.Property(s => s.Longitude).HasPrecision(9, 6);
                entity.Ignore(s => s.IsBrand);
            });
            modelBuilder.Entity<SlotImpression>(entity =>
            {
                entity.HasIndex(i => new { i.SlotId, i.UserId, i.Day }).IsUnique();
                entity.HasIndex(i => new { i.UserId, i.Day });
            });
            modelBuilder.Entity<Sponsor>(entity =>
            {
                entity.Property(s => s.Name).HasMaxLength(80);
                entity.Property(s => s.LogoUrl).HasMaxLength(300);
                entity.Property(s => s.WebsiteUrl).HasMaxLength(300);
                entity.Property(s => s.ContactEmail).HasMaxLength(200);
                entity.Property(s => s.Description).HasMaxLength(500);
            });
            modelBuilder.Entity<Sponsorship>(entity =>
            {
                entity.HasIndex(s => new { s.Placement, s.EndsAt });
                entity.Property(s => s.ScopeRef).HasMaxLength(100);
                entity.Property(s => s.SlotTitle).HasMaxLength(80);
                entity.Property(s => s.SlotBody).HasMaxLength(200);
                entity.HasOne(s => s.Sponsor).WithMany().HasForeignKey(s => s.SponsorId).OnDelete(DeleteBehavior.Cascade);
            });
            modelBuilder.Entity<SellerShowcase>(entity =>
            {
                // Una vetrina da venditore per persona e una per negozio
                entity.HasIndex(v => v.UserId).IsUnique().HasFilter("[StoreId] IS NULL");
                entity.HasIndex(v => v.StoreId).IsUnique().HasFilter("[StoreId] IS NOT NULL");
                entity.HasOne(v => v.Store).WithMany().HasForeignKey(v => v.StoreId).OnDelete(DeleteBehavior.Restrict);
                entity.HasIndex(v => v.Slug).IsUnique();
                entity.Property(v => v.Slug).HasMaxLength(40);
                entity.Property(v => v.DisplayName).HasMaxLength(60);
                entity.Property(v => v.Bio).HasMaxLength(500);
                entity.Property(v => v.CoverImageUrl).HasMaxLength(300);
                entity.Property(v => v.FeaturedCardIds).HasMaxLength(400);
                entity.HasOne(v => v.User).WithMany().HasForeignKey(v => v.UserId).OnDelete(DeleteBehavior.Cascade);
            });
            modelBuilder.Entity<FeatureUsage>(entity =>
            {
                entity.Property(f => f.Feature).HasMaxLength(60).IsRequired();
                entity.HasIndex(f => new { f.Day, f.Feature, f.UserId }).IsUnique();
                entity.HasIndex(f => new { f.Feature, f.Day });
            });
            modelBuilder.Entity<StoreTipSent>(entity =>
            {
                entity.Property(t => t.TipKey).HasMaxLength(40).IsRequired();
                entity.HasIndex(t => new { t.StoreId, t.SentAt });
            });
            modelBuilder.Entity<ShowcaseDailyStat>(entity =>
            {
                entity.HasIndex(s => new { s.ShowcaseId, s.Day }).IsUnique();
            });
            modelBuilder.Entity<ShowcaseVisit>(entity =>
            {
                entity.HasIndex(v => new { v.ShowcaseId, v.ViewerId, v.Day }).IsUnique();
                entity.HasIndex(v => new { v.ShowcaseId, v.Day });
            });
            modelBuilder.Entity<Promotion>(entity =>
            {
                entity.HasIndex(p => new { p.Status, p.Type, p.EndsAt });
                entity.HasIndex(p => p.OwnerUserId);
                entity.Property(p => p.Latitude).HasPrecision(9, 6);
                entity.Property(p => p.Longitude).HasPrecision(9, 6);
                entity.Property(p => p.RejectionReason).HasMaxLength(200);
                entity.Property(p => p.SlotTitle).HasMaxLength(80);
                entity.Property(p => p.SlotBody).HasMaxLength(200);
                entity.HasOne(p => p.OwnerUser).WithMany().HasForeignKey(p => p.OwnerUserId).OnDelete(DeleteBehavior.Restrict);
            });
            modelBuilder.Entity<PromotionDelivery>(entity =>
            {
                // Mai la stessa promozione due volte alla stessa persona
                entity.HasIndex(d => new { d.PromotionId, d.UserId }).IsUnique();
                entity.HasIndex(d => new { d.UserId, d.SentAt });
            });
            modelBuilder.Entity<PromotionReport>(entity =>
            {
                entity.HasIndex(r => new { r.PromotionId, r.UserId }).IsUnique();
                entity.Property(r => r.Reason).HasMaxLength(200);
            });
            modelBuilder.Entity<CardImageFingerprint>(entity =>
            {
                entity.HasIndex(f => f.CardInfoId).IsUnique();
                entity.Property(f => f.Vector).HasMaxLength(1024);
                entity.HasOne(f => f.CardInfo).WithMany().HasForeignKey(f => f.CardInfoId).OnDelete(DeleteBehavior.Cascade);
            });
            modelBuilder.Entity<LoyaltyProgram>(entity =>
            {
                entity.HasIndex(p => p.StoreId).IsUnique();
                entity.Property(p => p.RewardDescription).HasMaxLength(120);
                entity.HasOne(p => p.Store).WithMany().HasForeignKey(p => p.StoreId).OnDelete(DeleteBehavior.Cascade);
            });
            modelBuilder.Entity<LoyaltyCard>(entity =>
            {
                entity.HasIndex(c => new { c.StoreId, c.UserId }).IsUnique();
                entity.HasIndex(c => c.UserId);
                entity.HasOne(c => c.Store).WithMany().HasForeignKey(c => c.StoreId).OnDelete(DeleteBehavior.Cascade);
                entity.HasOne(c => c.User).WithMany().HasForeignKey(c => c.UserId).OnDelete(DeleteBehavior.Restrict);
            });
            modelBuilder.Entity<LoyaltyStamp>(entity =>
            {
                // Al massimo un timbro per tessera al giorno, anche con due scansioni contemporanee
                entity.HasIndex(s => new { s.LoyaltyCardId, s.Day }).IsUnique();
                entity.HasOne(s => s.LoyaltyCard).WithMany().HasForeignKey(s => s.LoyaltyCardId).OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<StoreDemandSnapshot>(entity =>
            {
                entity.HasIndex(s => s.StoreId).IsUnique();
                entity.HasOne(s => s.Store).WithMany().HasForeignKey(s => s.StoreId).OnDelete(DeleteBehavior.Cascade);
            });
            modelBuilder.Entity<StoreStockAlert>(entity =>
            {
                entity.HasIndex(a => new { a.UserId, a.SentAt });
                entity.HasIndex(a => new { a.StoreId, a.SentAt });
                entity.HasOne<User>().WithMany().HasForeignKey(a => a.UserId).OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<UserActiveDay>(entity =>
            {
                entity.HasKey(d => new { d.UserId, d.Day });
                entity.HasIndex(d => d.Day);
                entity.HasOne<User>().WithMany().HasForeignKey(d => d.UserId).OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<StoreMonthlyReport>(entity =>
            {
                entity.HasIndex(r => new { r.StoreId, r.Month }).IsUnique();
                entity.HasOne(r => r.Store).WithMany().HasForeignKey(r => r.StoreId).OnDelete(DeleteBehavior.Cascade);
            });

            // Attività dei negozi: solo inserimenti, lette per negozio e periodo
            modelBuilder.Entity<StoreActivity>(entity =>
            {
                entity.HasIndex(a => new { a.StoreId, a.OccurredAt });
                entity.HasIndex(a => a.OccurredAt);
            });

            // Negozio di provenienza: uno per utente
            modelBuilder.Entity<StoreAttribution>(entity =>
            {
                entity.HasIndex(a => a.UserId).IsUnique();
                entity.HasIndex(a => a.StoreId);
                entity.HasOne(a => a.User).WithMany().HasForeignKey(a => a.UserId).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(a => a.Store).WithMany().HasForeignKey(a => a.StoreId).OnDelete(DeleteBehavior.Restrict);
            });

            // Avvisi "Sono qui"
            modelBuilder.Entity<LocationBroadcast>(entity =>
            {
                entity.HasIndex(b => new { b.AuthorId, b.CreatedAt });
                entity.HasIndex(b => b.EndsAt);
                entity.HasOne(b => b.Author).WithMany().HasForeignKey(b => b.AuthorId).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(b => b.Store).WithMany().HasForeignKey(b => b.StoreId).OnDelete(DeleteBehavior.SetNull);
                entity.HasOne(b => b.Event).WithMany().HasForeignKey(b => b.EventId).OnDelete(DeleteBehavior.SetNull);
                entity.HasQueryFilter(b => !b.IsDeleted);
            });

            modelBuilder.Entity<ProcessedWebhookEvent>().HasIndex(e => new { e.Provider, e.EventId }).IsUnique();
            modelBuilder.Entity<UserSubscription>().HasIndex(s => s.ExternalSubscriptionId);

            // Negozi: un evento può essere ospitato da un negozio; eliminare il negozio non elimina gli eventi
            modelBuilder.Entity<Store>(entity =>
            {
                entity.HasIndex(s => new { s.Status, s.City });
                entity.HasIndex(s => s.OwnerId);
                entity.HasIndex(s => s.Slug).IsUnique().HasFilter("[Slug] IS NOT NULL");
                entity.HasOne(s => s.Owner).WithMany().HasForeignKey(s => s.OwnerId).OnDelete(DeleteBehavior.Restrict);
                entity.HasMany(s => s.Events).WithOne(e => e.Store!).HasForeignKey(e => e.StoreId).OnDelete(DeleteBehavior.SetNull);
            });

            // Sottoscrizioni Web Push: un endpoint appartiene a un solo utente
            modelBuilder.Entity<PushSubscription>(entity =>
            {
                entity.HasIndex(p => p.Endpoint).IsUnique();
                entity.HasIndex(p => p.UserId);
                entity.HasOne(p => p.User).WithMany().HasForeignKey(p => p.UserId).OnDelete(DeleteBehavior.Cascade);
            });

            // Appuntamenti di scambio
            modelBuilder.Entity<TradeMeetup>(entity =>
            {
                entity.HasIndex(m => new { m.TradeOfferId, m.Status });
                entity.HasIndex(m => new { m.Status, m.ScheduledAt });
                entity.HasOne(m => m.TradeOffer).WithMany().HasForeignKey(m => m.TradeOfferId).OnDelete(DeleteBehavior.Cascade);
                entity.HasOne(m => m.ProposedBy).WithMany().HasForeignKey(m => m.ProposedById).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(m => m.Store).WithMany().HasForeignKey(m => m.StoreId).OnDelete(DeleteBehavior.SetNull);
                entity.HasIndex(m => new { m.StoreId, m.ScheduledAt });
            });

            // Segnalazioni utenti
            modelBuilder.Entity<UserReport>(entity =>
            {
                entity.HasIndex(r => new { r.Status, r.CreatedAt });
                entity.HasIndex(r => r.ReportedUserId);
                entity.HasOne(r => r.Reporter).WithMany().HasForeignKey(r => r.ReporterId).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(r => r.ReportedUser).WithMany().HasForeignKey(r => r.ReportedUserId).OnDelete(DeleteBehavior.Restrict);
            });

            // TradeReview (NUOVO - feedback post-trade)
            // ============================================================
            modelBuilder.Entity<TradeReview>(entity =>
            {
                entity.HasIndex(tr => new { tr.TradeOfferId, tr.ReviewerId }).IsUnique();

                entity.HasOne(tr => tr.TradeOffer)
                      .WithMany(to => to.Reviews)
                      .HasForeignKey(tr => tr.TradeOfferId)
                      .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne(tr => tr.Reviewer)
                      .WithMany()
                      .HasForeignKey(tr => tr.ReviewerId)
                      .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(tr => tr.ReviewedUser)
                      .WithMany()
                      .HasForeignKey(tr => tr.ReviewedUserId)
                      .OnDelete(DeleteBehavior.Restrict);

                if (!isSqlite)
                    entity.HasCheckConstraint("CK_TradeReview_DifferentUsers", "[ReviewerId] != [ReviewedUserId]");
            });

            // ============================================================
            // SubscriptionPlan (NUOVO)
            // ============================================================
            modelBuilder.Entity<SubscriptionPlan>(entity =>
            {
                entity.HasIndex(sp => sp.Name).IsUnique();
                entity.Property(sp => sp.Price).HasPrecision(10, 2);
            });

            // ============================================================
            // UserSubscription (NUOVO)
            // ============================================================
            modelBuilder.Entity<UserSubscription>(entity =>
            {
                entity.HasIndex(us => new { us.UserId, us.Status });
                entity.Property(us => us.AmountPaid).HasPrecision(10, 2);

                entity.HasOne(us => us.User)
                      .WithMany(u => u.Subscriptions)
                      .HasForeignKey(us => us.UserId)
                      .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne(us => us.Plan)
                      .WithMany(sp => sp.Subscriptions)
                      .HasForeignKey(us => us.PlanId)
                      .OnDelete(DeleteBehavior.Restrict);
            });

            // ============================================================
            // Conversation (NUOVO - messaggistica)
            // ============================================================
            modelBuilder.Entity<Conversation>(entity =>
            {
                entity.HasIndex(c => new { c.User1Id, c.User2Id }).IsUnique();

                entity.HasOne(c => c.User1)
                      .WithMany()
                      .HasForeignKey(c => c.User1Id)
                      .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(c => c.User2)
                      .WithMany()
                      .HasForeignKey(c => c.User2Id)
                      .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(c => c.TradeOffer)
                      .WithMany(to => to.Conversations)
                      .HasForeignKey(c => c.TradeOfferId)
                      .OnDelete(DeleteBehavior.SetNull);

                if (!isSqlite)
                    entity.HasCheckConstraint("CK_Conversation_DifferentUsers", "[User1Id] != [User2Id]");
            });

            // ============================================================
            // Message (NUOVO)
            // ============================================================
            modelBuilder.Entity<Message>(entity =>
            {
                entity.HasIndex(m => new { m.ConversationId, m.CreatedAt });

                entity.HasOne(m => m.Conversation)
                      .WithMany(c => c.Messages)
                      .HasForeignKey(m => m.ConversationId)
                      .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne(m => m.Sender)
                      .WithMany()
                      .HasForeignKey(m => m.SenderId)
                      .OnDelete(DeleteBehavior.Restrict);
            });

            // ============================================================
            // Notification (NUOVO)
            // ============================================================
            modelBuilder.Entity<Notification>(entity =>
            {
                entity.HasIndex(n => new { n.UserId, n.IsRead });
                entity.HasIndex(n => new { n.UserId, n.Type });

                entity.HasOne(n => n.User)
                      .WithMany(u => u.Notifications)
                      .HasForeignKey(n => n.UserId)
                      .OnDelete(DeleteBehavior.Cascade);
            });

            // ============================================================
            // NotificationPreference
            // ============================================================
            modelBuilder.Entity<NotificationPreference>(entity =>
            {
                entity.HasIndex(p => new { p.UserId, p.Type }).IsUnique();

                entity.HasOne(p => p.User)
                      .WithMany(u => u.NotificationPreferences)
                      .HasForeignKey(p => p.UserId)
                      .OnDelete(DeleteBehavior.Cascade);
            });

            // ============================================================
            // SavedSearch (NUOVO - premium)
            // ============================================================
            modelBuilder.Entity<SavedSearch>(entity =>
            {
                entity.HasOne(ss => ss.User)
                      .WithMany(u => u.SavedSearches)
                      .HasForeignKey(ss => ss.UserId)
                      .OnDelete(DeleteBehavior.Cascade);
            });

            // ============================================================
            // Event (Eventi locali)
            // ============================================================
            modelBuilder.Entity<Event>(entity =>
            {
                entity.HasIndex(e => new { e.City, e.StartDate });
                entity.HasIndex(e => new { e.Status, e.StartDate });
                entity.Property(e => e.Latitude).HasPrecision(10, 8);
                entity.Property(e => e.Longitude).HasPrecision(11, 8);

                entity.HasOne(e => e.Organizer)
                      .WithMany()
                      .HasForeignKey(e => e.OrganizerId)
                      .OnDelete(DeleteBehavior.Restrict);
            });

            // ============================================================
            // EventParticipant
            // ============================================================
            modelBuilder.Entity<EventParticipant>(entity =>
            {
                entity.HasIndex(ep => new { ep.EventId, ep.UserId }).IsUnique();

                entity.HasOne(ep => ep.Event)
                      .WithMany(e => e.Participants)
                      .HasForeignKey(ep => ep.EventId)
                      .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne(ep => ep.User)
                      .WithMany()
                      .HasForeignKey(ep => ep.UserId)
                      .OnDelete(DeleteBehavior.Restrict);
            });

            // ============================================================
            // PriceHistory (Storico prezzi)
            // ============================================================
            modelBuilder.Entity<PriceHistory>(entity =>
            {
                entity.HasIndex(ph => new { ph.CardInfoId, ph.SnapshotDate }).IsUnique();
                entity.Property(ph => ph.PriceUsd).HasPrecision(10, 2);
                entity.Property(ph => ph.PriceUsdFoil).HasPrecision(10, 2);
                entity.Property(ph => ph.PriceEur).HasPrecision(10, 2);
                entity.Property(ph => ph.PriceEurFoil).HasPrecision(10, 2);

                entity.HasOne(ph => ph.CardInfo)
                      .WithMany()
                      .HasForeignKey(ph => ph.CardInfoId)
                      .OnDelete(DeleteBehavior.Cascade);
            });

            // ============================================================
            // PriceAlert (Alert prezzo)
            // ============================================================
            modelBuilder.Entity<PriceAlert>(entity =>
            {
                entity.HasIndex(pa => new { pa.UserId, pa.CardInfoId });
                entity.HasIndex(pa => new { pa.IsActive, pa.IsTriggered });
                entity.Property(pa => pa.TargetPrice).HasPrecision(10, 2);

                entity.HasOne(pa => pa.User)
                      .WithMany()
                      .HasForeignKey(pa => pa.UserId)
                      .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne(pa => pa.CardInfo)
                      .WithMany()
                      .HasForeignKey(pa => pa.CardInfoId)
                      .OnDelete(DeleteBehavior.Restrict);
            });

            // ============================================================
            // FavoriteCard (Preferiti carte altrui)
            // ============================================================
            modelBuilder.Entity<FavoriteCard>(entity =>
            {
                entity.HasIndex(fc => new { fc.UserId, fc.CardId }).IsUnique();

                entity.HasOne(fc => fc.User)
                      .WithMany(u => u.FavoriteCards)
                      .HasForeignKey(fc => fc.UserId)
                      .OnDelete(DeleteBehavior.NoAction);

                entity.HasOne(fc => fc.Card)
                      .WithMany()
                      .HasForeignKey(fc => fc.CardId)
                      .OnDelete(DeleteBehavior.NoAction);
            });

            // ============================================================
            // RBAC
            // ============================================================
            modelBuilder.Entity<Role>(entity =>
            {
                entity.HasIndex(r => r.Name).IsUnique();
                entity.Property(r => r.Name).IsRequired().HasMaxLength(50);
                entity.HasQueryFilter(r => !r.IsDeleted);
                entity.Navigation(r => r.RolePermissions).AutoInclude(false);
            });

            modelBuilder.Entity<Permission>(entity =>
            {
                entity.HasIndex(p => p.Name).IsUnique();
                entity.Property(p => p.Name).IsRequired().HasMaxLength(100);
                entity.HasIndex(p => p.Category);
                entity.HasQueryFilter(p => !p.IsDeleted);
                entity.Navigation(p => p.RolePermissions).AutoInclude(false);
            });

            modelBuilder.Entity<UserRole>(entity =>
            {
                entity.HasIndex(ur => new { ur.UserId, ur.RoleId }).IsUnique();

                entity.HasOne(ur => ur.User)
                      .WithMany(u => u.UserRoles)
                      .HasForeignKey(ur => ur.UserId)
                      .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne(ur => ur.Role)
                      .WithMany(r => r.UserRoles)
                      .HasForeignKey(ur => ur.RoleId)
                      .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(ur => ur.AssignedByUser)
                      .WithMany()
                      .HasForeignKey(ur => ur.AssignedBy)
                      .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<RolePermission>(entity =>
            {
                entity.HasKey(rp => new { rp.RoleId, rp.PermissionId });

                entity.HasOne(rp => rp.Role)
                      .WithMany(r => r.RolePermissions)
                      .HasForeignKey(rp => rp.RoleId)
                      .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne(rp => rp.Permission)
                      .WithMany(p => p.RolePermissions)
                      .HasForeignKey(rp => rp.PermissionId)
                      .OnDelete(DeleteBehavior.Cascade);

                entity.HasQueryFilter(rp => !rp.Role.IsDeleted && !rp.Permission.IsDeleted);
            });

            // ============================================================
            // AppConfig (Configurazioni di sistema)
            // ============================================================
            modelBuilder.Entity<AppConfig>(entity =>
            {
                entity.HasIndex(ac => ac.Key).IsUnique();
                entity.HasIndex(ac => ac.Category);
            });

            // ============================================================
            // AppConfigKey (Chiavi API e segreti)
            // ============================================================
            modelBuilder.Entity<AppConfigKey>(entity =>
            {
                entity.HasIndex(ak => new { ak.ServiceName, ak.KeyName }).IsUnique();
            });

            // ============================================================
            // Query filters per soft delete
            // ============================================================
            modelBuilder.Entity<LegalText>(entity =>
            {
                entity.HasIndex(t => new { t.Key, t.Language, t.Version }).IsUnique();
                entity.HasIndex(t => t.Kind);
            });

            modelBuilder.Entity<TradeOutcomeReport>(entity =>
            {
                entity.HasOne(r => r.TradeOffer).WithMany().HasForeignKey(r => r.TradeOfferId).OnDelete(DeleteBehavior.Cascade);
                entity.HasOne(r => r.User).WithMany().HasForeignKey(r => r.UserId).OnDelete(DeleteBehavior.NoAction);
                entity.Property(r => r.Details).HasMaxLength(1000);
                entity.HasIndex(r => new { r.TradeOfferId, r.UserId }).IsUnique();
                entity.HasIndex(r => r.CreatedAt);
            });

            modelBuilder.Entity<TradeOfferStoreItem>(entity =>
            {
                entity.HasOne(i => i.TradeOffer).WithMany(o => o.StoreItems).HasForeignKey(i => i.TradeOfferId).OnDelete(DeleteBehavior.Cascade);
                entity.HasOne(i => i.Store).WithMany().HasForeignKey(i => i.StoreId).OnDelete(DeleteBehavior.NoAction);
                entity.HasOne(i => i.Card).WithMany().HasForeignKey(i => i.CardId).OnDelete(DeleteBehavior.NoAction);
                entity.HasOne(i => i.Reservation).WithMany().HasForeignKey(i => i.ReservationId).OnDelete(DeleteBehavior.NoAction);
                entity.Property(i => i.PriceEur).HasPrecision(10, 2);
                entity.HasIndex(i => i.TradeOfferId);
            });

            modelBuilder.Entity<User>().HasQueryFilter(u => u.IsActive);
            modelBuilder.Entity<UserLocation>().HasQueryFilter(ul => !ul.IsDeleted);
            modelBuilder.Entity<Game>().HasQueryFilter(g => !g.IsDeleted);
            modelBuilder.Entity<CardSet>().HasQueryFilter(cs => !cs.IsDeleted);
            modelBuilder.Entity<CardInfo>().HasQueryFilter(ci => !ci.IsDeleted);
            modelBuilder.Entity<Card>().HasQueryFilter(c => !c.IsDeleted);
            modelBuilder.Entity<WishlistItem>().HasQueryFilter(wi => !wi.IsDeleted);
            modelBuilder.Entity<TradeOffer>().HasQueryFilter(to => !to.IsDeleted);
            modelBuilder.Entity<UserRole>().HasQueryFilter(ur => !ur.IsDeleted);
            modelBuilder.Entity<TradeOfferItem>().HasQueryFilter(toi => !toi.IsDeleted);
            modelBuilder.Entity<TradeReview>().HasQueryFilter(tr => !tr.IsDeleted);
            modelBuilder.Entity<SubscriptionPlan>().HasQueryFilter(sp => !sp.IsDeleted);
            modelBuilder.Entity<UserSubscription>().HasQueryFilter(us => !us.IsDeleted);
            modelBuilder.Entity<Conversation>().HasQueryFilter(c => !c.IsDeleted);
            modelBuilder.Entity<Message>().HasQueryFilter(m => !m.IsDeleted);
            modelBuilder.Entity<Notification>().HasQueryFilter(n => !n.IsDeleted);
            modelBuilder.Entity<SavedSearch>().HasQueryFilter(ss => !ss.IsDeleted);
            modelBuilder.Entity<Event>().HasQueryFilter(e => !e.IsDeleted);
            modelBuilder.Entity<Store>().HasQueryFilter(s => !s.IsDeleted);
            modelBuilder.Entity<EventParticipant>().HasQueryFilter(ep => !ep.IsDeleted);
            modelBuilder.Entity<PriceHistory>().HasQueryFilter(ph => !ph.IsDeleted);
            modelBuilder.Entity<PriceAlert>().HasQueryFilter(pa => !pa.IsDeleted);
            modelBuilder.Entity<FavoriteCard>().HasQueryFilter(fc => !fc.IsDeleted);
            modelBuilder.Entity<AppConfig>().HasQueryFilter(ac => !ac.IsDeleted);
            modelBuilder.Entity<AppConfigKey>().HasQueryFilter(ak => !ak.IsDeleted);
        }

        public override int SaveChanges()
        {
            UpdateTimestamps();
            return base.SaveChanges();
        }

        public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            UpdateTimestamps();
            return base.SaveChangesAsync(cancellationToken);
        }

        private void UpdateTimestamps()
        {
            var now = DateTime.UtcNow;

            var baseEntries = ChangeTracker.Entries<BaseEntity>();
            foreach (var entry in baseEntries)
            {
                switch (entry.State)
                {
                    case EntityState.Added:
                        entry.Entity.CreatedAt = now;
                        entry.Entity.UpdatedAt = now;
                        break;
                    case EntityState.Modified:
                        entry.Entity.UpdatedAt = now;
                        break;
                }
            }

            var userEntries = ChangeTracker.Entries<User>();
            foreach (var entry in userEntries)
            {
                switch (entry.State)
                {
                    case EntityState.Added:
                        entry.Entity.CreatedAt = now;
                        entry.Entity.UpdatedAt = now;
                        break;
                    case EntityState.Modified:
                        entry.Entity.UpdatedAt = now;
                        break;
                }
            }
        }
    }
}
