using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ArenaPulse.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "daily_seeds",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    challenge_date = table.Column<DateOnly>(type: "date", nullable: false),
                    seed_value = table.Column<int>(type: "integer", nullable: false),
                    modifier_name = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_daily_seeds", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "unlockables",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false),
                    name = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false),
                    category = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    description = table.Column<string>(type: "text", nullable: false),
                    coin_cost = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    is_default_unlocked = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_unlockables", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "users",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    email = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: false),
                    username = table.Column<string>(type: "varchar(50)", maxLength: 50, nullable: false),
                    password_hash = table.Column<string>(type: "text", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_users", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "game_runs",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    daily_seed_id = table.Column<Guid>(type: "uuid", nullable: true),
                    mode = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    seed_used = table.Column<int>(type: "integer", nullable: false),
                    started_at = table.Column<DateTime>(type: "timestamptz", nullable: false),
                    completed_at = table.Column<DateTime>(type: "timestamptz", nullable: true),
                    survival_seconds = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    score = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    kills = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    coins_earned = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    victory = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    is_validated = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_game_runs", x => x.id);
                    table.ForeignKey(
                        name: "FK_game_runs_daily_seeds_daily_seed_id",
                        column: x => x.daily_seed_id,
                        principalTable: "daily_seeds",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_game_runs_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "player_profiles",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    coin_balance = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    total_runs = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    total_kills = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    best_survival_seconds = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    updated_at = table.Column<DateTime>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_player_profiles", x => x.id);
                    table.ForeignKey(
                        name: "FK_player_profiles_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "player_unlockables",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    player_profile_id = table.Column<Guid>(type: "uuid", nullable: false),
                    unlockable_id = table.Column<Guid>(type: "uuid", nullable: false),
                    is_equipped = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    unlocked_at = table.Column<DateTime>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_player_unlockables", x => x.id);
                    table.ForeignKey(
                        name: "FK_player_unlockables_player_profiles_player_profile_id",
                        column: x => x.player_profile_id,
                        principalTable: "player_profiles",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_player_unlockables_unlockables_unlockable_id",
                        column: x => x.unlockable_id,
                        principalTable: "unlockables",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_daily_seeds_challenge_date",
                table: "daily_seeds",
                column: "challenge_date",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_game_runs_daily_seed_id_is_validated_score",
                table: "game_runs",
                columns: new[] { "daily_seed_id", "is_validated", "score" },
                descending: new[] { false, false, true });

            migrationBuilder.CreateIndex(
                name: "IX_game_runs_is_validated_score_survival_seconds",
                table: "game_runs",
                columns: new[] { "is_validated", "score", "survival_seconds" },
                descending: new[] { false, true, true });

            migrationBuilder.CreateIndex(
                name: "IX_game_runs_user_id",
                table: "game_runs",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "IX_player_profiles_user_id",
                table: "player_profiles",
                column: "user_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_player_unlockables_player_profile_id_unlockable_id",
                table: "player_unlockables",
                columns: new[] { "player_profile_id", "unlockable_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_player_unlockables_unlockable_id",
                table: "player_unlockables",
                column: "unlockable_id");

            migrationBuilder.CreateIndex(
                name: "IX_unlockables_code",
                table: "unlockables",
                column: "code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_users_email",
                table: "users",
                column: "email",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_users_username",
                table: "users",
                column: "username",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "game_runs");

            migrationBuilder.DropTable(
                name: "player_unlockables");

            migrationBuilder.DropTable(
                name: "daily_seeds");

            migrationBuilder.DropTable(
                name: "player_profiles");

            migrationBuilder.DropTable(
                name: "unlockables");

            migrationBuilder.DropTable(
                name: "users");
        }
    }
}
