using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Smart_MedWaste.Migrations
{
    /// <inheritdoc />
    public partial class UpdateNullAbleCulomns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ProcessingRecords_Shipments_ShipmentId",
                table: "ProcessingRecords");

            migrationBuilder.DropForeignKey(
                name: "FK_Shipments_Carrier_CarrierId",
                table: "Shipments");

            migrationBuilder.DropForeignKey(
                name: "FK_Shipments_Facilities_FacilityId",
                table: "Shipments");

            migrationBuilder.DropForeignKey(
                name: "FK_Shipments_Stations_StationId",
                table: "Shipments");

            migrationBuilder.DropForeignKey(
                name: "FK_TrackingLogs_Shipments_ShipmentId",
                table: "TrackingLogs");

            migrationBuilder.DropIndex(
                name: "IX_ProcessingRecords_ShipmentId",
                table: "ProcessingRecords");

            migrationBuilder.AlterColumn<int>(
                name: "ShipmentId",
                table: "TrackingLogs",
                type: "int",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AlterColumn<int>(
                name: "StationId",
                table: "Shipments",
                type: "int",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AlterColumn<int>(
                name: "FacilityId",
                table: "Shipments",
                type: "int",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AlterColumn<int>(
                name: "CarrierId",
                table: "Shipments",
                type: "int",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AlterColumn<int>(
                name: "ShipmentId",
                table: "ProcessingRecords",
                type: "int",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.CreateIndex(
                name: "IX_ProcessingRecords_ShipmentId",
                table: "ProcessingRecords",
                column: "ShipmentId",
                unique: true,
                filter: "[ShipmentId] IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_ProcessingRecords_Shipments_ShipmentId",
                table: "ProcessingRecords",
                column: "ShipmentId",
                principalTable: "Shipments",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_Shipments_Carrier_CarrierId",
                table: "Shipments",
                column: "CarrierId",
                principalTable: "Carrier",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_Shipments_Facilities_FacilityId",
                table: "Shipments",
                column: "FacilityId",
                principalTable: "Facilities",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_Shipments_Stations_StationId",
                table: "Shipments",
                column: "StationId",
                principalTable: "Stations",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_TrackingLogs_Shipments_ShipmentId",
                table: "TrackingLogs",
                column: "ShipmentId",
                principalTable: "Shipments",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ProcessingRecords_Shipments_ShipmentId",
                table: "ProcessingRecords");

            migrationBuilder.DropForeignKey(
                name: "FK_Shipments_Carrier_CarrierId",
                table: "Shipments");

            migrationBuilder.DropForeignKey(
                name: "FK_Shipments_Facilities_FacilityId",
                table: "Shipments");

            migrationBuilder.DropForeignKey(
                name: "FK_Shipments_Stations_StationId",
                table: "Shipments");

            migrationBuilder.DropForeignKey(
                name: "FK_TrackingLogs_Shipments_ShipmentId",
                table: "TrackingLogs");

            migrationBuilder.DropIndex(
                name: "IX_ProcessingRecords_ShipmentId",
                table: "ProcessingRecords");

            migrationBuilder.AlterColumn<int>(
                name: "ShipmentId",
                table: "TrackingLogs",
                type: "int",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.AlterColumn<int>(
                name: "StationId",
                table: "Shipments",
                type: "int",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.AlterColumn<int>(
                name: "FacilityId",
                table: "Shipments",
                type: "int",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.AlterColumn<int>(
                name: "CarrierId",
                table: "Shipments",
                type: "int",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.AlterColumn<int>(
                name: "ShipmentId",
                table: "ProcessingRecords",
                type: "int",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProcessingRecords_ShipmentId",
                table: "ProcessingRecords",
                column: "ShipmentId",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_ProcessingRecords_Shipments_ShipmentId",
                table: "ProcessingRecords",
                column: "ShipmentId",
                principalTable: "Shipments",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Shipments_Carrier_CarrierId",
                table: "Shipments",
                column: "CarrierId",
                principalTable: "Carrier",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Shipments_Facilities_FacilityId",
                table: "Shipments",
                column: "FacilityId",
                principalTable: "Facilities",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Shipments_Stations_StationId",
                table: "Shipments",
                column: "StationId",
                principalTable: "Stations",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_TrackingLogs_Shipments_ShipmentId",
                table: "TrackingLogs",
                column: "ShipmentId",
                principalTable: "Shipments",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
