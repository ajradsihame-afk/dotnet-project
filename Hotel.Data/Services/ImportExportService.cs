using System.Globalization;
using ClosedXML.Excel;
using CsvHelper;
using CsvHelper.Configuration;
using Hotel.Core.Entities;
using Hotel.Data.Models;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace Hotel.Data.Services;

/// <summary>Un tableau simple : des en-têtes + des lignes de texte. Sert pour l'export Excel et CSV.</summary>
public class DataTableSimple
{
    public string Name { get; set; } = "";
    public string[] Headers { get; set; } = Array.Empty<string>();
    public List<string[]> Rows { get; set; } = new();
}

/// <summary>Import / export des données en Excel (ClosedXML) et en CSV (CsvHelper).</summary>
public class ImportExportService
{
    private readonly HotelDbContext _db;
    public ImportExportService(HotelDbContext db) => _db = db;

    // Colonnes du fichier clients (les mêmes pour l'export et l'import)
    public static readonly string[] ClientColumns =
        { "Prénom", "Nom", "Téléphone", "Adresse", "Ville", "Pays", "Pièce d'identité" };

    // ===================== 1. Préparer les données à exporter =====================

    public async Task<DataTableSimple> GetClientsAsync()
    {
        var clients = await _db.Clients.AsNoTracking().OrderBy(c => c.LastName).ToListAsync();
        var table = new DataTableSimple { Name = "Clients", Headers = ClientColumns };
        foreach (var c in clients)
            table.Rows.Add(new[] { c.FirstName, c.LastName, c.Phone ?? "", c.Address ?? "", c.City ?? "", c.Country ?? "", c.IdDocumentNumber ?? "" });
        return table;
    }

    public async Task<DataTableSimple> GetReservationsAsync()
    {
        var list = await new ReservationService(_db).Full().OrderByDescending(r => r.CheckIn).ToListAsync();
        var table = new DataTableSimple
        {
            Name = "Réservations",
            Headers = new[] { "Référence", "Client", "Chambre", "Type", "Arrivée", "Départ", "Nuits", "Personnes", "Total", "Payé", "Solde", "Statut" }
        };
        foreach (var r in list.Select(ReservationService.ToRow))
            table.Rows.Add(new[] { r.Reference, r.ClientName, r.RoomNumber, r.RoomType, r.CheckIn.ToString("dd/MM/yyyy"),
                r.CheckOut.ToString("dd/MM/yyyy"), r.Nights.ToString(), r.Guests.ToString(), r.Total.ToString("0.00"),
                r.Paid.ToString("0.00"), r.Balance.ToString("0.00"), r.StatusLabel });
        return table;
    }

    public async Task<DataTableSimple> GetPaymentsAsync()
    {
        var list = await _db.Payments.AsNoTracking().Include(p => p.Reservation).ThenInclude(r => r.Client)
            .OrderByDescending(p => p.PaidAt).ToListAsync();
        var table = new DataTableSimple { Name = "Paiements", Headers = new[] { "Date", "Référence", "Client", "Montant", "Mode" } };
        foreach (var p in list)
            table.Rows.Add(new[] { p.PaidAt.ToString("dd/MM/yyyy"), p.Reservation.Reference,
                $"{p.Reservation.Client.FirstName} {p.Reservation.Client.LastName}", p.Amount.ToString("0.00"), FrLabels.Method(p.Method) });
        return table;
    }

    // ===================== 2. Écrire un fichier =====================

    /// <summary>Enregistre le tableau dans un fichier Excel (.xlsx).</summary>
    public static void SaveExcel(DataTableSimple table, string path)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add(table.Name);

        // Ligne 1 : les en-têtes en gras
        for (int col = 0; col < table.Headers.Length; col++)
        {
            sheet.Cell(1, col + 1).Value = table.Headers[col];
            sheet.Cell(1, col + 1).Style.Font.Bold = true;
        }
        // Lignes suivantes : les données
        for (int row = 0; row < table.Rows.Count; row++)
            for (int col = 0; col < table.Rows[row].Length; col++)
                sheet.Cell(row + 2, col + 1).Value = table.Rows[row][col];

        sheet.Columns().AdjustToContents();
        workbook.SaveAs(path);
        Log.Information("Export Excel : {Name} ({Count} lignes) → {Path}", table.Name, table.Rows.Count, path);
    }

    /// <summary>Enregistre le tableau dans un fichier CSV (séparateur « ; » pour Excel en français).</summary>
    public static void SaveCsv(DataTableSimple table, string path)
    {
        var config = new CsvConfiguration(CultureInfo.InvariantCulture) { Delimiter = ";" };
        using var writer = new StreamWriter(path, false, new System.Text.UTF8Encoding(true)); // UTF-8 avec BOM pour les accents
        using var csv = new CsvWriter(writer, config);

        foreach (var h in table.Headers) csv.WriteField(h);
        csv.NextRecord();
        foreach (var row in table.Rows)
        {
            foreach (var value in row) csv.WriteField(value);
            csv.NextRecord();
        }
        Log.Information("Export CSV : {Name} ({Count} lignes) → {Path}", table.Name, table.Rows.Count, path);
    }

    // ===================== 3. Lire un fichier (import) =====================

    /// <summary>Lit un fichier .xlsx ou .csv et renvoie les lignes (sans la ligne d'en-têtes).</summary>
    public static List<string[]> ReadFile(string path)
    {
        var rows = new List<string[]>();

        if (path.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase))
        {
            using var workbook = new XLWorkbook(path);
            var sheet = workbook.Worksheet(1);
            foreach (var row in sheet.RowsUsed().Skip(1))   // Skip(1) = on saute les en-têtes
                rows.Add(Enumerable.Range(1, ClientColumns.Length).Select(i => row.Cell(i).GetString().Trim()).ToArray());
        }
        else
        {
            var config = new CsvConfiguration(CultureInfo.InvariantCulture) { Delimiter = ";", HasHeaderRecord = true };
            using var reader = new StreamReader(path);
            using var csv = new CsvReader(reader, config);
            csv.Read(); csv.ReadHeader();
            while (csv.Read())
                rows.Add(Enumerable.Range(0, ClientColumns.Length).Select(i => (csv.GetField(i) ?? "").Trim()).ToArray());
        }
        return rows;
    }

    /// <summary>
    /// Importe des clients. Chaque ligne est vérifiée : si elle est fausse, elle est ignorée
    /// et une erreur est ajoutée au rapport. Les lignes correctes sont enregistrées.
    /// </summary>
    public async Task<List<string>> ImportClientsAsync(string path)
    {
        var report = new List<string>();
        var rows = ReadFile(path);
        int added = 0;

        for (int i = 0; i < rows.Count; i++)
        {
            var r = rows[i];
            var line = i + 2; // +2 car la ligne 1 du fichier contient les en-têtes

            // Validation ligne par ligne
            if (string.IsNullOrWhiteSpace(r[0])) { report.Add($"Ligne {line} : le prénom est obligatoire."); continue; }
            if (string.IsNullOrWhiteSpace(r[1])) { report.Add($"Ligne {line} : le nom est obligatoire."); continue; }
            if (r[2] != "" && !r[2].All(ch => char.IsDigit(ch) || ch == '+' || ch == ' '))
            { report.Add($"Ligne {line} : téléphone invalide ({r[2]})."); continue; }
            if (r[6] != "" && await _db.Clients.AnyAsync(c => c.IdDocumentNumber == r[6]))
            { report.Add($"Ligne {line} : un client avec la pièce d'identité {r[6]} existe déjà."); continue; }

            _db.Clients.Add(new Client
            {
                FirstName = r[0], LastName = r[1],
                Phone = NullIfEmpty(r[2]), Address = NullIfEmpty(r[3]), City = NullIfEmpty(r[4]),
                Country = NullIfEmpty(r[5]), IdDocumentNumber = NullIfEmpty(r[6])
            });
            await _db.SaveChangesAsync();
            added++;
        }

        report.Insert(0, $"{added} client(s) importé(s), {rows.Count - added} ligne(s) refusée(s).");
        Log.Information("Import clients depuis {Path} : {Added} ajoutés sur {Total}", path, added, rows.Count);
        return report;
    }

    private static string? NullIfEmpty(string s) => string.IsNullOrWhiteSpace(s) ? null : s;
}
