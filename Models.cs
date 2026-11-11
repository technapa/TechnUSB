using System.IO;

namespace TechnUSB;
public sealed class DiskVolume
{
    public string Letter { get; set; } = "";
    public string Name { get; set; } = "";
    public string FileSystem { get; set; } = "";
    public long Size { get; set; }
    public long Free { get; set; }
    public int DiskNumber { get; set; } = -1;
    public int PartitionNumber { get; set; }
    public string DiskId { get; set; } = "";
    public string VolumeId { get; set; } = "";
    public string Model { get; set; } = "";
    public string Vendor { get; set; } = "";
    public string Serial { get; set; } = "";
    public string Revision { get; set; } = "";
    public string Bus { get; set; } = "Inconnu";
    public string PnpId { get; set; } = "";
    public string UsbId { get; set; } = "";
    public long DiskSize { get; set; }
    public int SectorSize { get; set; } = 4096;
    public bool Removable { get; set; }
    public bool External { get; set; }
    public bool Protected { get; set; }
    public bool ReadOnly { get; set; }
    public string Root => Letter + @":\";
    public string Title => (string.IsNullOrWhiteSpace(Name) ? "Sans nom" : Name) + " (" + Letter + ":)";
    public string Category => Bus == "USB" ? (Removable ? "Clés USB" : "Disques / SSD USB") : "Autres disques";
    public string Summary => $"{Bus} · {Bytes(Size)}";
    public string Identity => VolumeId + "|" + DiskId;
    public bool CanFormat => External && !Protected && !ReadOnly && DiskNumber >= 0 && !string.IsNullOrWhiteSpace(DiskId);
    public string UsbSpeed { get; set; } = "Non disponible";
    public double UsbMaxMBps { get; set; }
    public static string Bytes(long value) => value >= 1_000_000_000_000 ? $"{value / 1e12:N2} To" : value >= 1_000_000_000 ? $"{value / 1e9:N1} Go" : $"{value / 1e6:N0} Mo";
    public Dictionary<string, string> Fields => new()
    {
        ["Nom du volume"] = Title, ["Point de montage"] = Root,
        ["Formatage actuel"] = FileSystem, ["Volume Windows"] = VolumeId,
        ["Disque physique"] = $"Disque {DiskNumber} · partition {PartitionNumber}",
        ["Capacité totale"] = Bytes(Size), ["Espace disponible"] = Bytes(Free),
        ["Taille du média"] = Bytes(DiskSize), ["Secteur logique"] = $"{SectorSize} octets",
        ["Bus / protocole"] = Bus, ["Fabricant"] = Vendor, ["Modèle"] = Model,
        ["Numéro de série"] = Serial, ["Révision"] = Revision,
        ["Amovible"] = Removable ? "Oui" : "Non", ["Externe confirmé"] = External ? "Oui" : "Non",
        ["Inscriptible"] = ReadOnly ? "Non" : "Oui", ["Disque système / démarrage"] = Protected ? "Oui" : "Non",
        ["Identifiant USB"] = string.IsNullOrEmpty(UsbId) ? "Non disponible" : UsbId,
        ["Vitesse USB négociée"] = UsbSpeed
    };
    public string Information => string.Join(Environment.NewLine, Fields.Select(x => $"{x.Key} : {x.Value}"));
}

public sealed record TestProgress(string Message, double Percent);
public sealed record SpeedResult(double Write, double Read, int MiB)
{
    public override string ToString() => $"Fichier : {MiB} Mio\nÉcriture : {Write:N1} Mo/s\nLecture : {Read:N1} Mo/s";
}
public sealed record LatencyResult(double WriteMs, double ReadMs)
{
    public string Finding => Math.Max(WriteMs, ReadMs) > 50 ? "Latence très élevée : l’Explorateur peut être lent sur ce support." : Math.Max(WriteMs, ReadMs) > 15 ? "Latence modérément élevée sur les petits accès." : "Latence sur petits accès normale.";
    public override string ToString() => $"Accès aléatoires de 4 Kio — 400 opérations\nÉcriture : {WriteMs:N2} ms · {1000 / WriteMs:N0} IOPS\nLecture : {ReadMs:N2} ms · {1000 / ReadMs:N0} IOPS\n{Finding}";
}
