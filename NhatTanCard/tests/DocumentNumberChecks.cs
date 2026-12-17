using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NhatTanCard.Data;
using NhatTanCard.Models;
using NhatTanCard.Services;

internal static class DocumentNumberChecks
{
    public static async Task Run(IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CardDb>();
        var nt = new Company { Name = "Công Ty TNHH HN Nhật Tân" };
        var hlp = new Company { Name = "Công Ty TNHH HN Hoàng Long Phát" };
        db.Companies.AddRange(nt, hlp); await db.SaveChangesAsync();
        void Check(bool valid, string label) { if (!valid) throw new InvalidOperationException(label); Console.WriteLine("PASS numbering: " + label); }
        Check(await DocumentNumbers.Next(db, nt.Id, false) == "NTN-000001" && await DocumentNumbers.Next(db, nt.Id, true) == "NTX-000001" &&
            await DocumentNumbers.Next(db, hlp.Id, false) == "HLPN-000001" && await DocumentNumbers.Next(db, hlp.Id, true) == "HLPX-000001",
            "receipt and sale defaults use the requested four prefixes");
        db.Documents.Add(new Document { CompanyId = nt.Id, Number = "NTN-000003" });
        db.ElectronicDocuments.Add(new ElectronicDocument { CompanyId = nt.Id, Number = "NTN-000005", Status = ElectronicDocumentStatus.Voided, RequestKey = Guid.NewGuid() });
        await db.SaveChangesAsync();
        Check(await DocumentNumbers.Next(db, nt.Id, false) == "NTN-000006" && await DocumentNumbers.Next(db, nt.Id, true) == "NTX-000001",
            "new direction prefixes share paper/electronic sequence and do not reuse cancelled numbers");
        Check(await DocumentNumbers.Next(db, nt.Id) == "NT-000001" && await DocumentNumbers.Next(db, hlp.Id) == "HLP-000001", "company prefixes start separate six-digit sequences");
        db.Documents.AddRange(new Document { CompanyId = nt.Id, Number = "NT-000007" }, new Document { CompanyId = nt.Id, Number = "NT-89D633E90FEE" });
        await db.SaveChangesAsync();
        Check(await DocumentNumbers.Next(db, nt.Id) == "NT-000008", "legacy random numbers do not affect the new sequence");
        db.ElectronicDocuments.Add(new ElectronicDocument { CompanyId = nt.Id, Number = "NT-000010", Status = ElectronicDocumentStatus.Voided, RequestKey = Guid.NewGuid() });
        await db.SaveChangesAsync();
        Check(await DocumentNumbers.Next(db, nt.Id) == "NT-000011" && await DocumentNumbers.Next(db, hlp.Id) == "HLP-000001", "paper and electronic share a company sequence and cancelled numbers remain reserved");
        db.Documents.Add(new Document { CompanyId = nt.Id, Number = "NT-999999" }); await db.SaveChangesAsync();
        try { await DocumentNumbers.Next(db, nt.Id); }
        catch (BusinessException) { Check(true, "sequence exhaustion cannot generate an invalid or duplicate number"); return; }
        throw new InvalidOperationException("Sequence overflow was accepted.");
    }
}
