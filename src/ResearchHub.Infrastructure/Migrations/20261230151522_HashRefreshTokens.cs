using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ResearchHub.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class HashRefreshTokens : Migration
    {
        /// <inheritdoc />
          protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(name: "Token", table: "RefreshTokens", newName: "TokenHash");
            migrationBuilder.RenameIndex(name: "IX_RefreshTokens_Token", table: "RefreshTokens", newName: "IX_RefreshTokens_TokenHash");

            // Replace each stored token with its SHA-256 hash (uppercase hex, as the app computes it),
            // so existing sessions keep working and no raw token stays in the database.
            migrationBuilder.Sql(
                "UPDATE RefreshTokens SET TokenHash = CONVERT(varchar(64), HASHBYTES('SHA2_256', CONVERT(varchar(200), TokenHash)), 2)");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // A hash cannot be turned back into the token, so sessions cannot survive a rollback.
            migrationBuilder.Sql("DELETE FROM RefreshTokens");

            migrationBuilder.RenameIndex(name: "IX_RefreshTokens_TokenHash", table: "RefreshTokens", newName: "IX_RefreshTokens_Token");
            migrationBuilder.RenameColumn(name: "TokenHash", table: "RefreshTokens", newName: "Token");
        }
    }
}
