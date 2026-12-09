using System.Security.Cryptography;
using System.Text.RegularExpressions;
using FlowFinance.Api.Data;
using FlowFinance.Api.Domain;
using FlowFinance.Api.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FlowFinance.Api.Controllers;

[ApiController]
[Route("api/invoice-imports")]
[Authorize]
public class InvoiceImportsController(FlowFinanceDbContext db) : ControllerBase
{
    private const int MaxPdfBytes = 10 * 1024 * 1024;
    private const int MaxExtractedTextLength = 50000;

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<InvoiceImportSummaryResponse>>> GetAll(
        CancellationToken cancellationToken)
    {
        var imports = await db.InvoiceImports.AsNoTracking()
            .OrderByDescending(x => x.CreatedAt)
            .Take(100)
            .Select(x => new InvoiceImportSummaryResponse(
                x.Id, x.FileName, x.Status, x.PageCount, x.CreatedAt, x.RevenueId))
            .ToListAsync(cancellationToken);
        return Ok(imports);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<InvoiceImportResponse>> GetById(
        Guid id,
        CancellationToken cancellationToken)
    {
        var invoiceImport = await db.InvoiceImports.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        return invoiceImport is null ? NotFound() : Ok(Map(invoiceImport));
    }

    [HttpGet("{id:guid}/file")]
    public async Task<IActionResult> DownloadFile(Guid id, CancellationToken cancellationToken)
    {
        var invoiceImport = await db.InvoiceImports.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        return invoiceImport is null
            ? NotFound()
            : File(invoiceImport.PdfBytes, "application/pdf", invoiceImport.FileName);
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    [RequestSizeLimit(MaxPdfBytes + 1024 * 1024)]
    public async Task<ActionResult<InvoiceImportResponse>> Upload(
        IFormFile? file,
        [FromForm] string? extractedText,
        [FromForm] int pageCount,
        CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0)
            return BadRequest("Selecione um arquivo PDF.");
        if (file.Length > MaxPdfBytes)
            return BadRequest("O PDF deve ter no máximo 10 MB.");
        if (pageCount is < 1 or > 50)
            return BadRequest("O PDF deve conter entre 1 e 50 páginas.");
        if (string.IsNullOrWhiteSpace(extractedText))
            extractedText = string.Empty;
        if (extractedText.Length > MaxExtractedTextLength)
            return BadRequest("O texto extraído excedeu o limite de 50.000 caracteres.");

        await using var memory = new MemoryStream((int)file.Length);
        await file.CopyToAsync(memory, cancellationToken);
        var bytes = memory.ToArray();
        if (!HasPdfSignature(bytes))
            return BadRequest("O conteúdo selecionado não é um arquivo PDF válido.");

        var contentHash = Convert.ToHexString(SHA256.HashData(bytes));
        var existingImport = await db.InvoiceImports.FirstOrDefaultAsync(
            x => x.ContentHash == contentHash,
            cancellationToken);
        if (existingImport is not null)
        {
            if (existingImport.Status == "Review")
                return Ok(Map(existingImport));
            return Conflict("Este mesmo PDF já foi importado como receita.");
        }

        var fileName = SanitizeFileName(file.FileName);
        if (string.IsNullOrWhiteSpace(fileName))
            fileName = "nota-fiscal.pdf";

        var invoiceImport = new InvoiceImport
        {
            FileName = fileName,
            ContentHash = contentHash,
            PdfBytes = bytes,
            ExtractedText = extractedText,
            PageCount = pageCount,
            Status = "Review"
        };
        db.InvoiceImports.Add(invoiceImport);
        await db.SaveChangesAsync(cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = invoiceImport.Id }, Map(invoiceImport));
    }

    [HttpPost("{id:guid}/confirm")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<InvoiceImportSummaryResponse>> Confirm(
        Guid id,
        InvoiceImportConfirmRequest request,
        CancellationToken cancellationToken)
    {
        var invoiceImport = await db.InvoiceImports.FirstOrDefaultAsync(
            x => x.Id == id, cancellationToken);
        if (invoiceImport is null)
            return NotFound();
        if (invoiceImport.Status == "Imported")
            return Ok(new InvoiceImportSummaryResponse(
                invoiceImport.Id,
                invoiceImport.FileName,
                invoiceImport.Status,
                invoiceImport.PageCount,
                invoiceImport.CreatedAt,
                invoiceImport.RevenueId));
        if (!ValidDate(request.Competence) || !ValidDate(request.ExpectedReceiptDate) ||
            (request.IssuedOn.HasValue && !ValidDate(request.IssuedOn.Value)))
            return BadRequest("Confira as datas da nota fiscal.");
        if (request.WithheldAmount > request.GrossAmount)
            return BadRequest("O valor retido não pode ser maior que o valor bruto.");

        var companyExists = await db.Companies.AnyAsync(
            x => x.Id == request.CompanyId && x.Active, cancellationToken);
        if (!companyExists)
            return BadRequest("Selecione uma empresa ativa.");
        var clientExists = await db.Clients.AnyAsync(
            x => x.Id == request.ClientId && x.Active, cancellationToken);
        if (!clientExists)
            return BadRequest("Selecione um cliente ativo.");
        if (!string.IsNullOrWhiteSpace(request.Reference) &&
            await db.Revenues.AnyAsync(x =>
                x.CompanyId == request.CompanyId &&
                x.ClientId == request.ClientId &&
                x.Competence == request.Competence &&
                x.Reference != null &&
                x.Reference.ToUpper() == request.Reference.Trim().ToUpper(),
                cancellationToken))
            return Conflict("Já existe uma receita desta empresa e cliente com a mesma referência nesta competência.");

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var revenue = new Revenue
        {
            CompanyId = request.CompanyId,
            ClientId = request.ClientId,
            Description = request.Description.Trim(),
            Reference = Clean(request.Reference),
            Competence = request.Competence,
            IssuedOn = request.IssuedOn,
            ExpectedReceiptDate = request.ExpectedReceiptDate,
            GrossAmount = request.GrossAmount,
            WithheldAmount = request.WithheldAmount,
            Notes = Clean(request.Notes)
        };
        db.Revenues.Add(revenue);
        invoiceImport.RevenueId = revenue.Id;
        invoiceImport.Status = "Imported";
        invoiceImport.ImportedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return Ok(new InvoiceImportSummaryResponse(
            invoiceImport.Id,
            invoiceImport.FileName,
            invoiceImport.Status,
            invoiceImport.PageCount,
            invoiceImport.CreatedAt,
            invoiceImport.RevenueId));
    }

    private static InvoiceImportResponse Map(InvoiceImport invoiceImport)
    {
        var text = invoiceImport.ExtractedText;
        return new InvoiceImportResponse(
            invoiceImport.Id,
            invoiceImport.FileName,
            invoiceImport.Status,
            invoiceImport.PageCount,
            text,
            FirstGroup(text, @"(?im)(?:n[uú]mero\s+(?:da\s+)?NFS-e|n[uú]mero\s+da\s+nota|n[ºo]\s*(?:da\s+)?nota)\s*:?\s*([A-Z0-9./-]+)"),
            FirstGroup(text, @"(?im)(?:data\s+de\s+emiss[aã]o|emiss[aã]o\s+da\s+NFS-e)\s*:?\s*(\d{2}/\d{2}/\d{4})"),
            FirstGroup(text, @"(?im)(?:valor\s+dos\s+servi[cç]os|valor\s+total\s+(?:da\s+)?(?:NFS-e|nota)|valor\s+l[ií]quido\s+da\s+nota)\s*:?\s*R?\$?\s*([\d.]+,\d{2})"),
            FirstGroup(text, @"(?is)(?:discrimina[cç][aã]o\s+dos\s+servi[cç]os|descri[cç][aã]o\s+dos\s+servi[cç]os)\s*:?\s*(.{2,200}?)(?:\r?\n\s*(?:valor|c[oó]digo|ISS|tomador|prestador|reten[cç][aã]o)\b|$)"),
            invoiceImport.CreatedAt);
    }

    private static string? FirstGroup(string text, string pattern)
    {
        var match = Regex.Match(text, pattern, RegexOptions.CultureInvariant);
        return match.Success ? match.Groups[1].Value.Trim() : null;
    }

    private static bool HasPdfSignature(byte[] bytes) =>
        bytes.Length >= 5 &&
        bytes[0] == 0x25 && bytes[1] == 0x50 && bytes[2] == 0x44 && bytes[3] == 0x46 && bytes[4] == 0x2D;

    private static string SanitizeFileName(string fileName)
    {
        var leafName = Path.GetFileName(fileName);
        var invalidCharacters = Path.GetInvalidFileNameChars();
        var sanitized = new string(leafName.Where(character => !invalidCharacters.Contains(character)).ToArray());
        return sanitized.Trim()[..Math.Min(sanitized.Trim().Length, 200)];
    }

    private static bool ValidDate(DateOnly date) => date > DateOnly.MinValue;

    private static string? Clean(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
