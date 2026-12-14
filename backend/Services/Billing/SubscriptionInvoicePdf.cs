using System.Globalization;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using TalentSphereAPI.Models;

namespace TalentSphereAPI.Services.Billing
{
    public interface ISubscriptionInvoicePdf
    {
        /// <param name="invoice">The invoice snapshot (amounts, buyer, seller, plan) — printed exactly as issued.</param>
        /// <param name="issuer">Current Pirnav platform branding and support contacts; null prints the plain Pirnav wordmark.</param>
        byte[] Render(SubscriptionInvoice invoice, InvoiceIssuer? issuer = null);
    }

    /// <summary>
    /// Who issues platform subscription invoices: always Pirnav, the owner of the SaaS platform (never the
    /// institute being billed). Read from Super Admin → Settings (General and Branding) when the PDF is drawn.
    /// </summary>
    public sealed record InvoiceIssuer(
        string Company = InvoiceIssuer.DefaultCompany,
        string Product = InvoiceIssuer.DefaultProduct,
        byte[]? Logo = null,
        string? SupportEmail = null,
        string? SupportPhone = null,
        string? Website = null)
    {
        public const string DefaultCompany = "Pirnav";
        public const string DefaultProduct = "Pirnav SaaS Platform";
    }

    /// <summary>
    /// Pirnav platform subscription invoice (Pirnav → registered organization), A4.
    /// Everything about the sale comes from the invoice's own snapshot, so later plan, price or settings
    /// changes never alter an issued invoice; only Pirnav's logo and support contacts are current.
    /// Tax is shown only when it was configured when the invoice was issued.
    /// </summary>
    public class SubscriptionInvoicePdf : ISubscriptionInvoicePdf
    {
        private const string Navy = "#092B63";
        private const string Navy2 = "#123F7A";
        private const string Gold = "#F2A900";
        private const string Ink = "#0F1B33";
        private const string Muted = "#5B6782";
        private const string Line = "#DCE3EF";
        private const string Soft = "#F5F8FC";
        private const string Green = "#15803D";
        private const string GreenSoft = "#ECF8F0";
        private const float HeaderHeight = 132;
        private static readonly CultureInfo India = new("en-IN");

        // Decorative header band: a curved navy panel behind INVOICE with a gold stripe (A4 width, 595pt).
        private const string HeaderArt = """
            <svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 595 132" preserveAspectRatio="none">
              <rect x="0" y="129" width="360" height="3" fill="#123F7A"/>
              <path d="M300 132 C360 132 372 0 438 0 L452 0 C386 0 374 132 314 132 Z" fill="#F2A900"/>
              <path d="M320 132 C380 132 392 0 458 0 L595 0 L595 132 Z" fill="#092B63"/>
              <path d="M470 0 L595 0 L595 18 C560 4 520 0 470 0 Z" fill="#123F7A"/>
            </svg>
            """;

        // Footer corner flourish (gold and secondary navy).
        private const string FooterArt = """
            <svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 120 64" preserveAspectRatio="none">
              <path d="M30 64 C60 64 90 30 120 0 L120 64 Z" fill="#F2A900"/>
              <path d="M58 64 C82 64 104 40 120 20 L120 64 Z" fill="#123F7A"/>
            </svg>
            """;

        private const string BankIcon = """
            <svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 48 48">
              <circle cx="24" cy="24" r="24" fill="#092B63"/>
              <path d="M24 11 L37 18 L11 18 Z" fill="#FFFFFF"/>
              <rect x="13" y="20" width="22" height="2.5" fill="#FFFFFF"/>
              <rect x="15" y="24" width="3" height="10" fill="#FFFFFF"/><rect x="22.5" y="24" width="3" height="10" fill="#FFFFFF"/><rect x="30" y="24" width="3" height="10" fill="#FFFFFF"/>
              <rect x="12" y="35" width="24" height="3" fill="#F2A900"/>
            </svg>
            """;

        private const string CardIcon = """
            <svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 48 48">
              <circle cx="24" cy="24" r="24" fill="#092B63"/>
              <rect x="11" y="15" width="26" height="18" rx="3" fill="#FFFFFF"/>
              <rect x="11" y="19" width="26" height="4" fill="#123F7A"/>
              <rect x="14" y="27" width="9" height="2.5" fill="#F2A900"/>
            </svg>
            """;

        private const string CheckIcon = """
            <svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 32 32">
              <circle cx="16" cy="16" r="16" fill="#15803D"/>
              <path d="M9 16.5 L14 21.5 L23.5 11.5" stroke="#FFFFFF" stroke-width="3" fill="none" stroke-linecap="round" stroke-linejoin="round"/>
            </svg>
            """;

        public byte[] Render(SubscriptionInvoice invoice, InvoiceIssuer? issuer = null)
        {
            QuestPDF.Settings.License = LicenseType.Community;
            issuer ??= new InvoiceIssuer();
            string Money(decimal v) => invoice.Currency == "INR" ? $"₹{v.ToString("N2", India)}" : $"{v.ToString("N2", India)} {invoice.Currency}";
            var paid = string.Equals(invoice.Status, "Paid", StringComparison.OrdinalIgnoreCase);
            var paymentDate = invoice.Payment?.VerifiedAt ?? invoice.Payment?.PaidOn;

            return Document.Create(doc => doc.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(0);
                page.PageColor(Colors.White);
                page.DefaultTextStyle(x => x.FontFamily("Arial").FontSize(10).FontColor(Ink));

                // ------------------------------------------------ header ------------------------------------------------
                page.Header().Height(HeaderHeight).Layers(layers =>
                {
                    layers.Layer().Svg(HeaderArt);
                    layers.PrimaryLayer().PaddingLeft(32).PaddingRight(26).Row(row =>
                    {
                        row.RelativeItem().AlignMiddle().Column(left =>
                        {
                            left.Item().Row(brand =>
                            {
                                brand.AutoItem().AlignMiddle().Element(e => Brand(e, issuer));
                                brand.AutoItem().PaddingHorizontal(12).AlignMiddle().Height(40).LineVertical(1).LineColor(Line);
                                brand.AutoItem().AlignMiddle().Width(96).Text(issuer.Product).FontSize(10).Italic().FontColor(Navy2).LineHeight(1.25f);
                            });
                            var seller = string.Join(" · ", new[] { invoice.SellerAddress, string.IsNullOrWhiteSpace(invoice.SellerGstNumber) ? null : $"GSTIN {invoice.SellerGstNumber}" }
                                .Where(s => !string.IsNullOrWhiteSpace(s)));
                            left.Item().PaddingTop(8).MaxWidth(270).Text(t =>
                            {
                                t.Span("Issued by ").FontSize(7.5f).FontColor(Muted);
                                t.Span(invoice.SellerName).FontSize(7.5f).SemiBold().FontColor(Navy);
                                if (seller.Length > 0) t.Span($" · {seller}").FontSize(7.5f).FontColor(Muted);
                            });
                        });

                        row.ConstantItem(170).AlignMiddle().Column(right =>
                        {
                            right.Item().AlignRight().Text("INVOICE").FontSize(30).ExtraBold().FontColor(Colors.White).LetterSpacing(0.04f);
                            right.Item().PaddingTop(6).AlignRight().Text(t =>
                            {
                                t.Span("Invoice No: ").FontSize(9).FontColor("#C9D6EC");
                                t.Span(invoice.InvoiceNumber).FontSize(9).Bold().FontColor(Colors.White);
                            });
                            right.Item().PaddingTop(2).AlignRight().Text(t =>
                            {
                                t.Span("Date: ").FontSize(9).FontColor("#C9D6EC");
                                t.Span(invoice.IssuedAt.ToString("dd MMM yyyy", CultureInfo.InvariantCulture)).FontSize(9).Bold().FontColor(Colors.White);
                            });
                        });
                    });
                });

                // ------------------------------------------------ content ------------------------------------------------
                page.Content().PaddingHorizontal(32).PaddingTop(22).Column(col =>
                {
                    col.Spacing(16);

                    col.Item().Row(row =>
                    {
                        row.Spacing(14);
                        row.RelativeItem().Element(e => Card(e, BankIcon, "BILL TO", c =>
                        {
                            c.Item().Text(invoice.BuyerName).FontSize(15).Bold().FontColor(Navy);
                            if (!string.IsNullOrWhiteSpace(invoice.BuyerCode)) Detail(c, "Organization code", invoice.BuyerCode);
                            if (!string.IsNullOrWhiteSpace(invoice.BuyerAddress)) c.Item().PaddingTop(2).Text(invoice.BuyerAddress).FontSize(9).FontColor(Muted);
                            if (!string.IsNullOrWhiteSpace(invoice.BuyerGstNumber)) Detail(c, "GSTIN", invoice.BuyerGstNumber);
                            if (!string.IsNullOrWhiteSpace(invoice.BuyerEmail)) Detail(c, "Billing email", invoice.BuyerEmail);
                        }));
                        row.RelativeItem().Element(e => Card(e, CardIcon, "PAYMENT", c =>
                        {
                            c.Item().Row(r =>
                            {
                                r.AutoItem().AlignMiddle().Text("Status").FontSize(9).FontColor(Muted);
                                r.AutoItem().PaddingLeft(8).AlignMiddle().Background(paid ? Green : "#B45309").CornerRadius(9)
                                    .PaddingVertical(2.5f).PaddingHorizontal(10).Text(invoice.Status).FontSize(9).Bold().FontColor(Colors.White);
                            });
                            if (!string.IsNullOrWhiteSpace(invoice.PaymentReference)) Detail(c, "UTR / reference", invoice.PaymentReference);
                            if (!string.IsNullOrWhiteSpace(invoice.Order?.OrderNumber)) Detail(c, "Order", invoice.Order!.OrderNumber);
                            if (paymentDate != null) Detail(c, "Payment date", paymentDate.Value.ToString("dd MMM yyyy", CultureInfo.InvariantCulture));
                        }));
                    });

                    col.Item().Table(table =>
                    {
                        table.ColumnsDefinition(c =>
                        {
                            c.RelativeColumn(5);
                            c.RelativeColumn(4);
                            c.RelativeColumn(2.4f);
                        });
                        table.Header(h =>
                        {
                            h.Cell().Background(Navy).PaddingVertical(9).PaddingHorizontal(12).Text("Description").FontColor(Colors.White).Bold();
                            h.Cell().Background(Navy).PaddingVertical(9).PaddingHorizontal(12).AlignCenter().Text("Billing period").FontColor(Colors.White).Bold();
                            h.Cell().Background(Navy).PaddingVertical(9).PaddingHorizontal(12).AlignRight().Text("Amount").FontColor(Colors.White).Bold();
                        });
                        IContainer Cell(IContainer c) => c.BorderBottom(1).BorderLeft(0).BorderColor(Line).PaddingVertical(11).PaddingHorizontal(12);
                        table.Cell().Element(Cell).Column(c =>
                        {
                            c.Item().Text($"{invoice.PlanName} subscription").SemiBold().FontColor(Navy);
                            c.Item().Text($"{invoice.BillingCycle} plan · {issuer.Product}").FontSize(8.5f).FontColor(Muted);
                        });
                        table.Cell().Element(Cell).AlignCenter().AlignMiddle()
                            .Text($"{invoice.PeriodStart.ToString("dd MMM yyyy", CultureInfo.InvariantCulture)} – {invoice.PeriodEnd.ToString("dd MMM yyyy", CultureInfo.InvariantCulture)}");
                        table.Cell().Element(Cell).AlignRight().AlignMiddle().Text(Money(invoice.BaseAmount)).SemiBold();
                    });

                    col.Item().Row(row =>
                    {
                        row.RelativeItem().AlignBottom().PaddingRight(24).Column(left =>
                        {
                            if (paid)
                            {
                                left.Item().Background(GreenSoft).Border(1).BorderColor("#BFE5CB").CornerRadius(8).Padding(12).Row(r =>
                                {
                                    r.ConstantItem(26).AlignMiddle().Svg(CheckIcon);
                                    r.RelativeItem().PaddingLeft(10).AlignMiddle().Column(t =>
                                    {
                                        t.Item().Text("Payment successfully received").Bold().FontColor(Green);
                                        t.Item().Text("Thank you for your payment!").FontSize(8.5f).Italic().FontColor(Muted);
                                    });
                                });
                            }
                            if (invoice.TaxAmount == 0)
                                left.Item().PaddingTop(8).Text("Tax not applied.").FontSize(8).FontColor(Muted);
                        });

                        row.ConstantItem(250).Border(1).BorderColor(Line).CornerRadius(8).Column(t =>
                        {
                            void Line2(string label, string value)
                            {
                                t.Item().Background(Soft).PaddingVertical(6).PaddingHorizontal(12).Row(r =>
                                {
                                    r.RelativeItem().Text(label).FontColor(Muted);
                                    r.AutoItem().Text(value).SemiBold();
                                });
                            }
                            Line2("Subtotal", Money(invoice.BaseAmount));
                            if (invoice.DiscountAmount > 0) Line2("Discount", $"− {Money(invoice.DiscountAmount)}");
                            if (invoice.TaxAmount > 0) Line2($"{invoice.TaxLabel ?? "GST"} ({invoice.TaxPercent:0.##}%)", Money(invoice.TaxAmount));
                            t.Item().Background(Navy).PaddingVertical(9).PaddingHorizontal(12).Row(r =>
                            {
                                r.RelativeItem().Text("Total").FontSize(12).Bold().FontColor(Colors.White);
                                r.AutoItem().Text(Money(invoice.TotalAmount)).FontSize(12).Bold().FontColor(Colors.White);
                            });
                            if (paid)
                            {
                                t.Item().PaddingVertical(7).PaddingHorizontal(12).Row(r =>
                                {
                                    r.RelativeItem().Text("Amount paid").Bold().FontColor(Green);
                                    r.AutoItem().Text(Money(invoice.TotalAmount)).Bold().FontColor(Green);
                                });
                            }
                        });
                    });
                });

                // ------------------------------------------------ footer ------------------------------------------------
                page.Footer().Height(64).Layers(layers =>
                {
                    layers.Layer().Background(Navy);
                    layers.Layer().AlignRight().Width(120).Height(64).Svg(FooterArt);
                    layers.PrimaryLayer().PaddingLeft(32).PaddingRight(120).Row(row =>
                    {
                        var contacts = new[] { issuer.SupportEmail, issuer.Website, issuer.SupportPhone }.Where(c => !string.IsNullOrWhiteSpace(c)).ToList();
                        row.RelativeItem().AlignMiddle().Text(t =>
                        {
                            if (contacts.Count == 0) t.Span($"{issuer.Product} subscription invoice").FontSize(8.5f).FontColor("#C9D6EC");
                            for (var i = 0; i < contacts.Count; i++)
                            {
                                if (i > 0) t.Span("   |   ").FontSize(8.5f).FontColor(Gold);
                                t.Span(contacts[i]!).FontSize(8.5f).FontColor(Colors.White);
                            }
                        });
                        row.ConstantItem(150).AlignMiddle().Column(c =>
                        {
                            c.Item().Text($"Thank you for choosing {issuer.Company}!").FontSize(8.5f).Bold().Italic().FontColor(Colors.White);
                            c.Item().Text(t =>
                            {
                                t.Span("Page ").FontSize(7.5f).FontColor("#C9D6EC");
                                t.CurrentPageNumber().FontSize(7.5f).FontColor("#C9D6EC");
                                t.Span(" of ").FontSize(7.5f).FontColor("#C9D6EC");
                                t.TotalPages().FontSize(7.5f).FontColor("#C9D6EC");
                            });
                        });
                    });
                });
            })).GeneratePdf();
        }

        private static void Brand(IContainer container, InvoiceIssuer issuer)
        {
            // Decode first: an unreadable logo file must fall back to the wordmark, not break the invoice.
            Image? logo = null;
            if (issuer.Logo is { Length: > 0 })
            {
                try { logo = Image.FromBinaryData(issuer.Logo); }
                catch (Exception) { logo = null; }
            }
            if (logo != null)
            {
                container.Width(170).Height(52).Image(logo).FitArea();
                return;
            }
            container.Column(c =>
            {
                c.Item().Text(issuer.Company.ToUpperInvariant()).FontSize(26).ExtraBold().FontColor(Navy).LetterSpacing(0.06f);
                c.Item().Text("Software Solutions Pvt Ltd").FontSize(8).Italic().FontColor(Navy2);
            });
        }

        private static void Card(IContainer container, string icon, string title, Action<ColumnDescriptor> body)
        {
            container.Border(1).BorderColor(Line).Background(Soft).CornerRadius(10).Padding(14).Row(row =>
            {
                row.ConstantItem(40).Height(40).Svg(icon);
                row.RelativeItem().PaddingLeft(12).Column(c =>
                {
                    c.Spacing(2);
                    c.Item().Text(title).FontSize(9).Bold().FontColor(Navy2).LetterSpacing(0.08f);
                    body(c);
                });
            });
        }

        private static void Detail(ColumnDescriptor c, string label, string value) =>
            c.Item().Text(t =>
            {
                t.Span($"{label}: ").FontSize(9).FontColor(Muted);
                t.Span(value).FontSize(9).FontColor(Ink);
            });
    }
}
