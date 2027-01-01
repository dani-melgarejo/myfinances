using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ZZApp.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class UserIdsAsGuid : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(name: "FK_AspNetRoleClaims_AspNetRoles_RoleId", table: "AspNetRoleClaims");
            migrationBuilder.DropForeignKey(name: "FK_AspNetUserClaims_AspNetUsers_UserId", table: "AspNetUserClaims");
            migrationBuilder.DropForeignKey(name: "FK_AspNetUserLogins_AspNetUsers_UserId", table: "AspNetUserLogins");
            migrationBuilder.DropForeignKey(name: "FK_AspNetUserRoles_AspNetRoles_RoleId", table: "AspNetUserRoles");
            migrationBuilder.DropForeignKey(name: "FK_AspNetUserRoles_AspNetUsers_UserId", table: "AspNetUserRoles");
            migrationBuilder.DropForeignKey(name: "FK_AspNetUserTokens_AspNetUsers_UserId", table: "AspNetUserTokens");
            migrationBuilder.DropForeignKey(name: "FK_movements_AspNetUsers_UserId", table: "movements");
            migrationBuilder.DropForeignKey(name: "FK_possessions_AspNetUsers_UserId", table: "possessions");

            migrationBuilder.DropIndex(name: "IX_AspNetRoleClaims_RoleId", table: "AspNetRoleClaims");
            migrationBuilder.DropIndex(name: "IX_AspNetUserClaims_UserId", table: "AspNetUserClaims");
            migrationBuilder.DropIndex(name: "IX_AspNetUserLogins_UserId", table: "AspNetUserLogins");
            migrationBuilder.DropIndex(name: "IX_AspNetUserRoles_RoleId", table: "AspNetUserRoles");
            migrationBuilder.DropIndex(name: "IX_movements_UserId", table: "movements");
            migrationBuilder.DropIndex(name: "IX_possessions_UserId", table: "possessions");

            migrationBuilder.DropPrimaryKey(name: "PK_AspNetUserRoles", table: "AspNetUserRoles");
            migrationBuilder.DropPrimaryKey(name: "PK_AspNetUserTokens", table: "AspNetUserTokens");
            migrationBuilder.DropPrimaryKey(name: "PK_AspNetUsers", table: "AspNetUsers");
            migrationBuilder.DropPrimaryKey(name: "PK_AspNetRoles", table: "AspNetRoles");

            migrationBuilder.Sql("ALTER TABLE [AspNetUsers] ALTER COLUMN [Id] uniqueidentifier NOT NULL;");
            migrationBuilder.Sql("ALTER TABLE [AspNetRoles] ALTER COLUMN [Id] uniqueidentifier NOT NULL;");
            migrationBuilder.Sql("ALTER TABLE [AspNetRoleClaims] ALTER COLUMN [RoleId] uniqueidentifier NOT NULL;");
            migrationBuilder.Sql("ALTER TABLE [AspNetUserClaims] ALTER COLUMN [UserId] uniqueidentifier NOT NULL;");
            migrationBuilder.Sql("ALTER TABLE [AspNetUserLogins] ALTER COLUMN [UserId] uniqueidentifier NOT NULL;");
            migrationBuilder.Sql("ALTER TABLE [AspNetUserRoles] ALTER COLUMN [UserId] uniqueidentifier NOT NULL;");
            migrationBuilder.Sql("ALTER TABLE [AspNetUserRoles] ALTER COLUMN [RoleId] uniqueidentifier NOT NULL;");
            migrationBuilder.Sql("ALTER TABLE [AspNetUserTokens] ALTER COLUMN [UserId] uniqueidentifier NOT NULL;");
            migrationBuilder.Sql("ALTER TABLE [movements] ALTER COLUMN [UserId] uniqueidentifier NULL;");
            migrationBuilder.Sql("ALTER TABLE [possessions] ALTER COLUMN [UserId] uniqueidentifier NULL;");

            migrationBuilder.AddPrimaryKey(name: "PK_AspNetRoles", table: "AspNetRoles", column: "Id");
            migrationBuilder.AddPrimaryKey(name: "PK_AspNetUsers", table: "AspNetUsers", column: "Id");
            migrationBuilder.AddPrimaryKey(name: "PK_AspNetUserTokens", table: "AspNetUserTokens", columns: new[] { "UserId", "LoginProvider", "Name" });
            migrationBuilder.AddPrimaryKey(name: "PK_AspNetUserRoles", table: "AspNetUserRoles", columns: new[] { "UserId", "RoleId" });

            migrationBuilder.CreateIndex(name: "IX_AspNetRoleClaims_RoleId", table: "AspNetRoleClaims", column: "RoleId");
            migrationBuilder.CreateIndex(name: "IX_AspNetUserClaims_UserId", table: "AspNetUserClaims", column: "UserId");
            migrationBuilder.CreateIndex(name: "IX_AspNetUserLogins_UserId", table: "AspNetUserLogins", column: "UserId");
            migrationBuilder.CreateIndex(name: "IX_AspNetUserRoles_RoleId", table: "AspNetUserRoles", column: "RoleId");
            migrationBuilder.CreateIndex(name: "IX_movements_UserId", table: "movements", column: "UserId");
            migrationBuilder.CreateIndex(name: "IX_possessions_UserId", table: "possessions", column: "UserId");

            migrationBuilder.AddForeignKey(name: "FK_AspNetRoleClaims_AspNetRoles_RoleId", table: "AspNetRoleClaims", column: "RoleId", principalTable: "AspNetRoles", principalColumn: "Id", onDelete: ReferentialAction.Cascade);
            migrationBuilder.AddForeignKey(name: "FK_AspNetUserClaims_AspNetUsers_UserId", table: "AspNetUserClaims", column: "UserId", principalTable: "AspNetUsers", principalColumn: "Id", onDelete: ReferentialAction.Cascade);
            migrationBuilder.AddForeignKey(name: "FK_AspNetUserLogins_AspNetUsers_UserId", table: "AspNetUserLogins", column: "UserId", principalTable: "AspNetUsers", principalColumn: "Id", onDelete: ReferentialAction.Cascade);
            migrationBuilder.AddForeignKey(name: "FK_AspNetUserRoles_AspNetRoles_RoleId", table: "AspNetUserRoles", column: "RoleId", principalTable: "AspNetRoles", principalColumn: "Id", onDelete: ReferentialAction.Cascade);
            migrationBuilder.AddForeignKey(name: "FK_AspNetUserRoles_AspNetUsers_UserId", table: "AspNetUserRoles", column: "UserId", principalTable: "AspNetUsers", principalColumn: "Id", onDelete: ReferentialAction.Cascade);
            migrationBuilder.AddForeignKey(name: "FK_AspNetUserTokens_AspNetUsers_UserId", table: "AspNetUserTokens", column: "UserId", principalTable: "AspNetUsers", principalColumn: "Id", onDelete: ReferentialAction.Cascade);
            migrationBuilder.AddForeignKey(name: "FK_movements_AspNetUsers_UserId", table: "movements", column: "UserId", principalTable: "AspNetUsers", principalColumn: "Id");
            migrationBuilder.AddForeignKey(name: "FK_possessions_AspNetUsers_UserId", table: "possessions", column: "UserId", principalTable: "AspNetUsers", principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(name: "FK_AspNetRoleClaims_AspNetRoles_RoleId", table: "AspNetRoleClaims");
            migrationBuilder.DropForeignKey(name: "FK_AspNetUserClaims_AspNetUsers_UserId", table: "AspNetUserClaims");
            migrationBuilder.DropForeignKey(name: "FK_AspNetUserLogins_AspNetUsers_UserId", table: "AspNetUserLogins");
            migrationBuilder.DropForeignKey(name: "FK_AspNetUserRoles_AspNetRoles_RoleId", table: "AspNetUserRoles");
            migrationBuilder.DropForeignKey(name: "FK_AspNetUserRoles_AspNetUsers_UserId", table: "AspNetUserRoles");
            migrationBuilder.DropForeignKey(name: "FK_AspNetUserTokens_AspNetUsers_UserId", table: "AspNetUserTokens");
            migrationBuilder.DropForeignKey(name: "FK_movements_AspNetUsers_UserId", table: "movements");
            migrationBuilder.DropForeignKey(name: "FK_possessions_AspNetUsers_UserId", table: "possessions");

            migrationBuilder.DropIndex(name: "IX_AspNetRoleClaims_RoleId", table: "AspNetRoleClaims");
            migrationBuilder.DropIndex(name: "IX_AspNetUserClaims_UserId", table: "AspNetUserClaims");
            migrationBuilder.DropIndex(name: "IX_AspNetUserLogins_UserId", table: "AspNetUserLogins");
            migrationBuilder.DropIndex(name: "IX_AspNetUserRoles_RoleId", table: "AspNetUserRoles");
            migrationBuilder.DropIndex(name: "IX_movements_UserId", table: "movements");
            migrationBuilder.DropIndex(name: "IX_possessions_UserId", table: "possessions");

            migrationBuilder.DropPrimaryKey(name: "PK_AspNetUserRoles", table: "AspNetUserRoles");
            migrationBuilder.DropPrimaryKey(name: "PK_AspNetUserTokens", table: "AspNetUserTokens");
            migrationBuilder.DropPrimaryKey(name: "PK_AspNetUsers", table: "AspNetUsers");
            migrationBuilder.DropPrimaryKey(name: "PK_AspNetRoles", table: "AspNetRoles");

            migrationBuilder.Sql("ALTER TABLE [AspNetUsers] ALTER COLUMN [Id] nvarchar(450) NOT NULL;");
            migrationBuilder.Sql("UPDATE [AspNetUsers] SET [Id] = LOWER([Id]);");
            migrationBuilder.Sql("ALTER TABLE [AspNetRoles] ALTER COLUMN [Id] nvarchar(450) NOT NULL;");
            migrationBuilder.Sql("UPDATE [AspNetRoles] SET [Id] = LOWER([Id]);");
            migrationBuilder.Sql("ALTER TABLE [AspNetRoleClaims] ALTER COLUMN [RoleId] nvarchar(450) NOT NULL;");
            migrationBuilder.Sql("UPDATE [AspNetRoleClaims] SET [RoleId] = LOWER([RoleId]);");
            migrationBuilder.Sql("ALTER TABLE [AspNetUserClaims] ALTER COLUMN [UserId] nvarchar(450) NOT NULL;");
            migrationBuilder.Sql("UPDATE [AspNetUserClaims] SET [UserId] = LOWER([UserId]);");
            migrationBuilder.Sql("ALTER TABLE [AspNetUserLogins] ALTER COLUMN [UserId] nvarchar(450) NOT NULL;");
            migrationBuilder.Sql("UPDATE [AspNetUserLogins] SET [UserId] = LOWER([UserId]);");
            migrationBuilder.Sql("ALTER TABLE [AspNetUserRoles] ALTER COLUMN [UserId] nvarchar(450) NOT NULL;");
            migrationBuilder.Sql("UPDATE [AspNetUserRoles] SET [UserId] = LOWER([UserId]);");
            migrationBuilder.Sql("ALTER TABLE [AspNetUserRoles] ALTER COLUMN [RoleId] nvarchar(450) NOT NULL;");
            migrationBuilder.Sql("UPDATE [AspNetUserRoles] SET [RoleId] = LOWER([RoleId]);");
            migrationBuilder.Sql("ALTER TABLE [AspNetUserTokens] ALTER COLUMN [UserId] nvarchar(450) NOT NULL;");
            migrationBuilder.Sql("UPDATE [AspNetUserTokens] SET [UserId] = LOWER([UserId]);");
            migrationBuilder.Sql("ALTER TABLE [movements] ALTER COLUMN [UserId] nvarchar(450) NULL;");
            migrationBuilder.Sql("UPDATE [movements] SET [UserId] = LOWER([UserId]);");
            migrationBuilder.Sql("ALTER TABLE [possessions] ALTER COLUMN [UserId] nvarchar(450) NULL;");
            migrationBuilder.Sql("UPDATE [possessions] SET [UserId] = LOWER([UserId]);");

            migrationBuilder.AddPrimaryKey(name: "PK_AspNetRoles", table: "AspNetRoles", column: "Id");
            migrationBuilder.AddPrimaryKey(name: "PK_AspNetUsers", table: "AspNetUsers", column: "Id");
            migrationBuilder.AddPrimaryKey(name: "PK_AspNetUserTokens", table: "AspNetUserTokens", columns: new[] { "UserId", "LoginProvider", "Name" });
            migrationBuilder.AddPrimaryKey(name: "PK_AspNetUserRoles", table: "AspNetUserRoles", columns: new[] { "UserId", "RoleId" });

            migrationBuilder.CreateIndex(name: "IX_AspNetRoleClaims_RoleId", table: "AspNetRoleClaims", column: "RoleId");
            migrationBuilder.CreateIndex(name: "IX_AspNetUserClaims_UserId", table: "AspNetUserClaims", column: "UserId");
            migrationBuilder.CreateIndex(name: "IX_AspNetUserLogins_UserId", table: "AspNetUserLogins", column: "UserId");
            migrationBuilder.CreateIndex(name: "IX_AspNetUserRoles_RoleId", table: "AspNetUserRoles", column: "RoleId");
            migrationBuilder.CreateIndex(name: "IX_movements_UserId", table: "movements", column: "UserId");
            migrationBuilder.CreateIndex(name: "IX_possessions_UserId", table: "possessions", column: "UserId");

            migrationBuilder.AddForeignKey(name: "FK_AspNetRoleClaims_AspNetRoles_RoleId", table: "AspNetRoleClaims", column: "RoleId", principalTable: "AspNetRoles", principalColumn: "Id", onDelete: ReferentialAction.Cascade);
            migrationBuilder.AddForeignKey(name: "FK_AspNetUserClaims_AspNetUsers_UserId", table: "AspNetUserClaims", column: "UserId", principalTable: "AspNetUsers", principalColumn: "Id", onDelete: ReferentialAction.Cascade);
            migrationBuilder.AddForeignKey(name: "FK_AspNetUserLogins_AspNetUsers_UserId", table: "AspNetUserLogins", column: "UserId", principalTable: "AspNetUsers", principalColumn: "Id", onDelete: ReferentialAction.Cascade);
            migrationBuilder.AddForeignKey(name: "FK_AspNetUserRoles_AspNetRoles_RoleId", table: "AspNetUserRoles", column: "RoleId", principalTable: "AspNetRoles", principalColumn: "Id", onDelete: ReferentialAction.Cascade);
            migrationBuilder.AddForeignKey(name: "FK_AspNetUserRoles_AspNetUsers_UserId", table: "AspNetUserRoles", column: "UserId", principalTable: "AspNetUsers", principalColumn: "Id", onDelete: ReferentialAction.Cascade);
            migrationBuilder.AddForeignKey(name: "FK_AspNetUserTokens_AspNetUsers_UserId", table: "AspNetUserTokens", column: "UserId", principalTable: "AspNetUsers", principalColumn: "Id", onDelete: ReferentialAction.Cascade);
            migrationBuilder.AddForeignKey(name: "FK_movements_AspNetUsers_UserId", table: "movements", column: "UserId", principalTable: "AspNetUsers", principalColumn: "Id");
            migrationBuilder.AddForeignKey(name: "FK_possessions_AspNetUsers_UserId", table: "possessions", column: "UserId", principalTable: "AspNetUsers", principalColumn: "Id");
        }
    }
}
