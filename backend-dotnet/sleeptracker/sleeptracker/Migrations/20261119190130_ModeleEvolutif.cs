using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace sleeptracker.Migrations
{
    /// <inheritdoc />
    public partial class ModeleEvolutif : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Base existante : refuse de migrer des données qui seraient perdues ou impossibles à rattacher
            // (type ou catégorie vide, tag de plus de 100 caractères). Rien n'est modifié dans ce cas.
            migrationBuilder.Sql(@"
                DECLARE @types int = (SELECT COUNT(*) FROM Articles WHERE LTRIM(RTRIM(Type)) = '');
                DECLARE @categories int = (SELECT COUNT(*) FROM Equipment WHERE LTRIM(RTRIM(Category)) = '');
                DECLARE @tags int = (SELECT COUNT(*) FROM Articles a CROSS APPLY STRING_SPLIT(a.Tags, ',') s
                                     WHERE LEN(LTRIM(RTRIM(s.value))) > 100);
                IF @types + @categories + @tags > 0
                BEGIN
                    DECLARE @message nvarchar(2048) = CONCAT(
                        N'Migration ModeleEvolutif annulée, aucune donnée modifiée. À corriger avant de relancer : ',
                        @types, N' article(s) avec Articles.Type vide, ',
                        @categories, N' matériel(s) avec Equipment.Category vide, ',
                        @tags, N' tag(s) de plus de 100 caractères dans Articles.Tags.');
                    THROW 50000, @message, 1;
                END
            ");

            migrationBuilder.DropForeignKey(
                name: "FK_ArticleComments_AspNetUsers_UserId",
                table: "ArticleComments");

            migrationBuilder.DropForeignKey(
                name: "FK_ArticleLikes_AspNetUsers_UserId",
                table: "ArticleLikes");

            migrationBuilder.DropForeignKey(
                name: "FK_AuditLogs_AspNetUsers_AffectedUserId",
                table: "AuditLogs");

            migrationBuilder.DropForeignKey(
                name: "FK_AuditLogs_AspNetUsers_PerformedByUserId",
                table: "AuditLogs");

            migrationBuilder.DropForeignKey(
                name: "FK_CreditTransactions_AspNetUsers_UserId",
                table: "CreditTransactions");

            migrationBuilder.DropForeignKey(
                name: "FK_EquipmentComments_AspNetUsers_UserId",
                table: "EquipmentComments");

            migrationBuilder.DropForeignKey(
                name: "FK_EquipmentLikes_AspNetUsers_UserId",
                table: "EquipmentLikes");

            migrationBuilder.DropForeignKey(
                name: "FK_HabitEntries_AspNetUsers_UserId",
                table: "HabitEntries");

            migrationBuilder.DropForeignKey(
                name: "FK_Orders_AspNetUsers_UserId",
                table: "Orders");

            migrationBuilder.DropForeignKey(
                name: "FK_Reports_AspNetUsers_UserId",
                table: "Reports");

            migrationBuilder.DropForeignKey(
                name: "FK_SleepEntries_AspNetUsers_UserId",
                table: "SleepEntries");

            migrationBuilder.DropForeignKey(
                name: "FK_SleepScores_AspNetUsers_UserId",
                table: "SleepScores");

            migrationBuilder.DropCheckConstraint(
                name: "CK_UserPreference_Theme",
                table: "UserPreferences");

            migrationBuilder.DropCheckConstraint(
                name: "CK_AuditLog_Action",
                table: "AuditLogs");

            migrationBuilder.DropCheckConstraint(
                name: "CK_AuditLog_Category",
                table: "AuditLogs");

            migrationBuilder.AlterColumn<string>(
                name: "Theme",
                table: "UserPreferences",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: false,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AlterColumn<string>(
                name: "UserId",
                table: "Orders",
                type: "nvarchar(450)",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(450)");

            migrationBuilder.AddColumn<int>(
                name: "CreditPackageId",
                table: "Orders",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "CategoryId",
                table: "Equipment",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AlterColumn<string>(
                name: "UserId",
                table: "CreditTransactions",
                type: "nvarchar(450)",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(450)");

            migrationBuilder.AlterColumn<string>(
                name: "PerformedByUserId",
                table: "AuditLogs",
                type: "nvarchar(450)",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(450)");

            migrationBuilder.AlterColumn<string>(
                name: "Category",
                table: "AuditLogs",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: false,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AlterColumn<string>(
                name: "Action",
                table: "AuditLogs",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: false,
                oldClrType: typeof(int),
                oldType: "int");

            // Enums ouverts : les valeurs déjà enregistrées passent du numéro au nom (ex. '0' → 'Login')
            migrationBuilder.Sql(@"
                UPDATE UserPreferences SET Theme = CASE Theme WHEN '0' THEN 'Crepuscule' WHEN '1' THEN 'Nuit' ELSE Theme END;
                UPDATE AuditLogs SET
                    Category = CASE Category WHEN '0' THEN 'Authentication' WHEN '1' THEN 'UserManagement' WHEN '2' THEN 'AdminManagement' WHEN '3' THEN 'Article' WHEN '4' THEN 'Equipment' WHEN '5' THEN 'Credit' WHEN '6' THEN 'Report' ELSE Category END,
                    Action = CASE Action WHEN '0' THEN 'Login' WHEN '1' THEN 'Logout' WHEN '2' THEN 'UpdateProfile' WHEN '3' THEN 'ChangeUserStatus' WHEN '4' THEN 'CreateAdmin' WHEN '5' THEN 'DisableAdmin' WHEN '6' THEN 'AssignAdminRole' WHEN '7' THEN 'ChangeAdminRole' WHEN '8' THEN 'CreateArticle' WHEN '9' THEN 'UpdateArticle' WHEN '10' THEN 'DeleteArticle' WHEN '11' THEN 'ModerateComment' WHEN '12' THEN 'CreateEquipment' WHEN '13' THEN 'UpdateEquipment' WHEN '14' THEN 'DeleteEquipment' WHEN '15' THEN 'PurchaseCredits' WHEN '16' THEN 'GenerateReport' WHEN '17' THEN 'DownloadReport' WHEN '18' THEN 'SendReportByEmail' WHEN '19' THEN 'ExportUserData' WHEN '20' THEN 'DeleteAccount' ELSE Action END;
            ");

            migrationBuilder.AddColumn<int>(
                name: "TypeId",
                table: "Articles",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "ArticleTypes",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ArticleTypes", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "CreditPackages",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Credits = table.Column<int>(type: "int", nullable: false),
                    PriceUsd = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CreditPackages", x => x.Id);
                    table.CheckConstraint("CK_CreditPackage_Credits", "Credits > 0");
                    table.CheckConstraint("CK_CreditPackage_PriceUsd", "PriceUsd >= 0");
                });

            migrationBuilder.CreateTable(
                name: "EquipmentCategories",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EquipmentCategories", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Tags",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Tags", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ArticleTags",
                columns: table => new
                {
                    ArticleId = table.Column<int>(type: "int", nullable: false),
                    TagId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ArticleTags", x => new { x.ArticleId, x.TagId });
                    table.ForeignKey(
                        name: "FK_ArticleTags_Articles_ArticleId",
                        column: x => x.ArticleId,
                        principalTable: "Articles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ArticleTags_Tags_TagId",
                        column: x => x.TagId,
                        principalTable: "Tags",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "ArticleTypes",
                columns: new[] { "Id", "Name" },
                values: new object[,]
                {
                    { 1, "Conseil" },
                    { 2, "Témoignage" },
                    { 3, "Science" }
                });

            migrationBuilder.InsertData(
                table: "CreditPackages",
                columns: new[] { "Id", "Credits", "IsActive", "Name", "PriceUsd" },
                values: new object[] { 1, 30, true, "30 crédits", 10.00m });

            migrationBuilder.InsertData(
                table: "EquipmentCategories",
                columns: new[] { "Id", "Name" },
                values: new object[,]
                {
                    { 1, "Accessoire" },
                    { 2, "Literie" },
                    { 3, "Aromathérapie" },
                    { 4, "Environnement" },
                    { 5, "Réveil" },
                    { 6, "Complément" }
                });

            // Base existante : reprend les anciens textes libres dans les nouvelles tables avant de supprimer les colonnes
            migrationBuilder.Sql(@"
                INSERT INTO ArticleTypes (Name)
                SELECT DISTINCT LTRIM(RTRIM(a.Type)) FROM Articles a
                WHERE LTRIM(RTRIM(a.Type)) <> ''
                  AND NOT EXISTS (SELECT 1 FROM ArticleTypes t WHERE t.Name = LTRIM(RTRIM(a.Type)));
                UPDATE a SET TypeId = t.Id FROM Articles a
                JOIN ArticleTypes t ON t.Name = LTRIM(RTRIM(a.Type));

                INSERT INTO EquipmentCategories (Name)
                SELECT DISTINCT LTRIM(RTRIM(e.Category)) FROM Equipment e
                WHERE LTRIM(RTRIM(e.Category)) <> ''
                  AND NOT EXISTS (SELECT 1 FROM EquipmentCategories c WHERE c.Name = LTRIM(RTRIM(e.Category)));
                UPDATE e SET CategoryId = c.Id FROM Equipment e
                JOIN EquipmentCategories c ON c.Name = LTRIM(RTRIM(e.Category));

                INSERT INTO Tags (Name)
                SELECT DISTINCT LTRIM(RTRIM(s.value)) FROM Articles a
                CROSS APPLY STRING_SPLIT(a.Tags, ',') s
                WHERE LTRIM(RTRIM(s.value)) <> ''
                  AND NOT EXISTS (SELECT 1 FROM Tags t WHERE t.Name = LTRIM(RTRIM(s.value)));
                INSERT INTO ArticleTags (ArticleId, TagId)
                SELECT DISTINCT a.Id, t.Id FROM Articles a
                CROSS APPLY STRING_SPLIT(a.Tags, ',') s
                JOIN Tags t ON t.Name = LTRIM(RTRIM(s.value));
            ");

            migrationBuilder.DropColumn(
                name: "Category",
                table: "Equipment");

            migrationBuilder.DropColumn(
                name: "Tags",
                table: "Articles");

            migrationBuilder.DropColumn(
                name: "Type",
                table: "Articles");

            migrationBuilder.CreateIndex(
                name: "IX_Orders_CreditPackageId",
                table: "Orders",
                column: "CreditPackageId");

            migrationBuilder.CreateIndex(
                name: "IX_Equipment_CategoryId",
                table: "Equipment",
                column: "CategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_Articles_TypeId",
                table: "Articles",
                column: "TypeId");

            migrationBuilder.CreateIndex(
                name: "IX_ArticleTags_TagId",
                table: "ArticleTags",
                column: "TagId");

            migrationBuilder.CreateIndex(
                name: "IX_ArticleTypes_Name",
                table: "ArticleTypes",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_EquipmentCategories_Name",
                table: "EquipmentCategories",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Tags_Name",
                table: "Tags",
                column: "Name",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_ArticleComments_AspNetUsers_UserId",
                table: "ArticleComments",
                column: "UserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_ArticleLikes_AspNetUsers_UserId",
                table: "ArticleLikes",
                column: "UserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Articles_ArticleTypes_TypeId",
                table: "Articles",
                column: "TypeId",
                principalTable: "ArticleTypes",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_AuditLogs_AspNetUsers_AffectedUserId",
                table: "AuditLogs",
                column: "AffectedUserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_AuditLogs_AspNetUsers_PerformedByUserId",
                table: "AuditLogs",
                column: "PerformedByUserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_CreditTransactions_AspNetUsers_UserId",
                table: "CreditTransactions",
                column: "UserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_Equipment_EquipmentCategories_CategoryId",
                table: "Equipment",
                column: "CategoryId",
                principalTable: "EquipmentCategories",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_EquipmentComments_AspNetUsers_UserId",
                table: "EquipmentComments",
                column: "UserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_EquipmentLikes_AspNetUsers_UserId",
                table: "EquipmentLikes",
                column: "UserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_HabitEntries_AspNetUsers_UserId",
                table: "HabitEntries",
                column: "UserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Orders_AspNetUsers_UserId",
                table: "Orders",
                column: "UserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_Orders_CreditPackages_CreditPackageId",
                table: "Orders",
                column: "CreditPackageId",
                principalTable: "CreditPackages",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Reports_AspNetUsers_UserId",
                table: "Reports",
                column: "UserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_SleepEntries_AspNetUsers_UserId",
                table: "SleepEntries",
                column: "UserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_SleepScores_AspNetUsers_UserId",
                table: "SleepScores",
                column: "UserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Le retour arrière échoue si des commandes, transactions ou journaux ont été anonymisés
            // (UserId ou PerformedByUserId à null) : EF remplace ces null par '' pour repasser la colonne en NOT NULL,
            // puis la recréation de la clé étrangère vers AspNetUsers échoue (aucun utilisateur d'Id '').

            migrationBuilder.DropForeignKey(
                name: "FK_ArticleComments_AspNetUsers_UserId",
                table: "ArticleComments");

            migrationBuilder.DropForeignKey(
                name: "FK_ArticleLikes_AspNetUsers_UserId",
                table: "ArticleLikes");

            migrationBuilder.DropForeignKey(
                name: "FK_Articles_ArticleTypes_TypeId",
                table: "Articles");

            migrationBuilder.DropForeignKey(
                name: "FK_AuditLogs_AspNetUsers_AffectedUserId",
                table: "AuditLogs");

            migrationBuilder.DropForeignKey(
                name: "FK_AuditLogs_AspNetUsers_PerformedByUserId",
                table: "AuditLogs");

            migrationBuilder.DropForeignKey(
                name: "FK_CreditTransactions_AspNetUsers_UserId",
                table: "CreditTransactions");

            migrationBuilder.DropForeignKey(
                name: "FK_Equipment_EquipmentCategories_CategoryId",
                table: "Equipment");

            migrationBuilder.DropForeignKey(
                name: "FK_EquipmentComments_AspNetUsers_UserId",
                table: "EquipmentComments");

            migrationBuilder.DropForeignKey(
                name: "FK_EquipmentLikes_AspNetUsers_UserId",
                table: "EquipmentLikes");

            migrationBuilder.DropForeignKey(
                name: "FK_HabitEntries_AspNetUsers_UserId",
                table: "HabitEntries");

            migrationBuilder.DropForeignKey(
                name: "FK_Orders_AspNetUsers_UserId",
                table: "Orders");

            migrationBuilder.DropForeignKey(
                name: "FK_Orders_CreditPackages_CreditPackageId",
                table: "Orders");

            migrationBuilder.DropForeignKey(
                name: "FK_Reports_AspNetUsers_UserId",
                table: "Reports");

            migrationBuilder.DropForeignKey(
                name: "FK_SleepEntries_AspNetUsers_UserId",
                table: "SleepEntries");

            migrationBuilder.DropForeignKey(
                name: "FK_SleepScores_AspNetUsers_UserId",
                table: "SleepScores");

            migrationBuilder.AddColumn<string>(
                name: "Category",
                table: "Equipment",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Tags",
                table: "Articles",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Type",
                table: "Articles",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "");

            // Retour arrière : remet les textes libres à partir des nouvelles tables avant de les supprimer
            migrationBuilder.Sql(@"
                UPDATE a SET Type = t.Name FROM Articles a JOIN ArticleTypes t ON t.Id = a.TypeId;
                UPDATE e SET Category = c.Name FROM Equipment e JOIN EquipmentCategories c ON c.Id = e.CategoryId;
                UPDATE a SET Tags = x.Tags FROM Articles a
                JOIN (SELECT at.ArticleId, STRING_AGG(CONVERT(nvarchar(max), t.Name), ',') AS Tags
                      FROM ArticleTags at JOIN Tags t ON t.Id = at.TagId
                      GROUP BY at.ArticleId) x ON x.ArticleId = a.Id;
            ");

            migrationBuilder.DropTable(
                name: "ArticleTags");

            migrationBuilder.DropTable(
                name: "ArticleTypes");

            migrationBuilder.DropTable(
                name: "CreditPackages");

            migrationBuilder.DropTable(
                name: "EquipmentCategories");

            migrationBuilder.DropTable(
                name: "Tags");

            migrationBuilder.DropIndex(
                name: "IX_Orders_CreditPackageId",
                table: "Orders");

            migrationBuilder.DropIndex(
                name: "IX_Equipment_CategoryId",
                table: "Equipment");

            migrationBuilder.DropIndex(
                name: "IX_Articles_TypeId",
                table: "Articles");

            migrationBuilder.DropColumn(
                name: "CreditPackageId",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "CategoryId",
                table: "Equipment");

            migrationBuilder.DropColumn(
                name: "TypeId",
                table: "Articles");

            // Retour arrière des enums : du nom au numéro (ex. 'Login' → '0')
            migrationBuilder.Sql(@"
                UPDATE UserPreferences SET Theme = CASE Theme WHEN 'Crepuscule' THEN '0' WHEN 'Nuit' THEN '1' ELSE Theme END;
                UPDATE AuditLogs SET
                    Category = CASE Category WHEN 'Authentication' THEN '0' WHEN 'UserManagement' THEN '1' WHEN 'AdminManagement' THEN '2' WHEN 'Article' THEN '3' WHEN 'Equipment' THEN '4' WHEN 'Credit' THEN '5' WHEN 'Report' THEN '6' ELSE Category END,
                    Action = CASE Action WHEN 'Login' THEN '0' WHEN 'Logout' THEN '1' WHEN 'UpdateProfile' THEN '2' WHEN 'ChangeUserStatus' THEN '3' WHEN 'CreateAdmin' THEN '4' WHEN 'DisableAdmin' THEN '5' WHEN 'AssignAdminRole' THEN '6' WHEN 'ChangeAdminRole' THEN '7' WHEN 'CreateArticle' THEN '8' WHEN 'UpdateArticle' THEN '9' WHEN 'DeleteArticle' THEN '10' WHEN 'ModerateComment' THEN '11' WHEN 'CreateEquipment' THEN '12' WHEN 'UpdateEquipment' THEN '13' WHEN 'DeleteEquipment' THEN '14' WHEN 'PurchaseCredits' THEN '15' WHEN 'GenerateReport' THEN '16' WHEN 'DownloadReport' THEN '17' WHEN 'SendReportByEmail' THEN '18' WHEN 'ExportUserData' THEN '19' WHEN 'DeleteAccount' THEN '20' ELSE Action END;
            ");

            migrationBuilder.AlterColumn<int>(
                name: "Theme",
                table: "UserPreferences",
                type: "int",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(50)",
                oldMaxLength: 50);

            migrationBuilder.AlterColumn<string>(
                name: "UserId",
                table: "Orders",
                type: "nvarchar(450)",
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "nvarchar(450)",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "UserId",
                table: "CreditTransactions",
                type: "nvarchar(450)",
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "nvarchar(450)",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "PerformedByUserId",
                table: "AuditLogs",
                type: "nvarchar(450)",
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "nvarchar(450)",
                oldNullable: true);

            migrationBuilder.AlterColumn<int>(
                name: "Category",
                table: "AuditLogs",
                type: "int",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(50)",
                oldMaxLength: 50);

            migrationBuilder.AlterColumn<int>(
                name: "Action",
                table: "AuditLogs",
                type: "int",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(50)",
                oldMaxLength: 50);

            migrationBuilder.AddCheckConstraint(
                name: "CK_UserPreference_Theme",
                table: "UserPreferences",
                sql: "Theme IN (0, 1)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_AuditLog_Action",
                table: "AuditLogs",
                sql: "Action BETWEEN 0 AND 20");

            migrationBuilder.AddCheckConstraint(
                name: "CK_AuditLog_Category",
                table: "AuditLogs",
                sql: "Category BETWEEN 0 AND 6");

            migrationBuilder.AddForeignKey(
                name: "FK_ArticleComments_AspNetUsers_UserId",
                table: "ArticleComments",
                column: "UserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ArticleLikes_AspNetUsers_UserId",
                table: "ArticleLikes",
                column: "UserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_AuditLogs_AspNetUsers_AffectedUserId",
                table: "AuditLogs",
                column: "AffectedUserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_AuditLogs_AspNetUsers_PerformedByUserId",
                table: "AuditLogs",
                column: "PerformedByUserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_CreditTransactions_AspNetUsers_UserId",
                table: "CreditTransactions",
                column: "UserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_EquipmentComments_AspNetUsers_UserId",
                table: "EquipmentComments",
                column: "UserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_EquipmentLikes_AspNetUsers_UserId",
                table: "EquipmentLikes",
                column: "UserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_HabitEntries_AspNetUsers_UserId",
                table: "HabitEntries",
                column: "UserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Orders_AspNetUsers_UserId",
                table: "Orders",
                column: "UserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Reports_AspNetUsers_UserId",
                table: "Reports",
                column: "UserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SleepEntries_AspNetUsers_UserId",
                table: "SleepEntries",
                column: "UserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SleepScores_AspNetUsers_UserId",
                table: "SleepScores",
                column: "UserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
