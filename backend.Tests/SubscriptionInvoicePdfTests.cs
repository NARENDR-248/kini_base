using System.Text;
using TalentSphereAPI.Models;
using TalentSphereAPI.Services.Billing;
using Xunit;

namespace backend.Tests
{
    /// <summary>
    /// The Pirnav-branded platform subscription invoice renders for any tenant from the invoice snapshot alone.
    /// Set INVOICE_SAMPLE_DIR to also write the sample PDFs there for a visual check.
    /// </summary>
    public class SubscriptionInvoicePdfTests
    {
        private static SubscriptionInvoice Invoice(string buyer, string code, string number, Action<SubscriptionInvoice>? change = null)
        {
            var invoice = new SubscriptionInvoice
            {
                InvoiceId = 1, InvoiceNumber = number, OrganizationId = 3, OrderId = 1,
                SellerName = "PIRNAV Software Solutions Pvt. Ltd.", SellerAddress = "Bengaluru, Karnataka, India",
                BuyerName = buyer, BuyerCode = code, BuyerAddress = "Testville, Karnataka, India", BuyerEmail = "billing@example.test",
                PlanName = "Basic", BillingCycle = BillingCycle.Monthly,
                PeriodStart = new DateTime(2026, 11, 26), PeriodEnd = new DateTime(2026, 12, 26),
                BaseAmount = 1999m, TotalAmount = 1999m, Currency = "INR", PaymentReference = "612345678901", Status = "Paid",
                IssuedAt = new DateTime(2026, 11, 26, 10, 30, 0),
                Order = new SubscriptionOrder { OrderNumber = "SO-20261126-4F859459" },
                Payment = new SubscriptionPayment { PaidOn = new DateTime(2026, 11, 26), Utr = "612345678901" },
            };
            change?.Invoke(invoice);
            return invoice;
        }

        private static InvoiceIssuer Issuer()
        {
            // The repository's Pirnav logo stands in for the one uploaded in Settings → Branding.
            var dir = AppContext.BaseDirectory;
            string? logoPath = null;
            for (var d = new DirectoryInfo(dir); d != null && logoPath == null; d = d.Parent)
            {
                var candidate = Path.Combine(d.FullName, "frontend", "public", "assets", "pirnav-logo.png");
                if (File.Exists(candidate)) logoPath = candidate;
            }
            return new InvoiceIssuer(Logo: logoPath == null ? null : File.ReadAllBytes(logoPath),
                SupportEmail: "support@pirnav.com", SupportPhone: "+91 98765 43210", Website: "www.pirnav.com");
        }

        private static void AssertPdf(byte[] pdf, string sampleName)
        {
            Assert.True(pdf.Length > 2000);
            Assert.Equal("%PDF", Encoding.ASCII.GetString(pdf, 0, 4));
            var dir = Environment.GetEnvironmentVariable("INVOICE_SAMPLE_DIR");
            if (!string.IsNullOrWhiteSpace(dir))
            {
                Directory.CreateDirectory(dir);
                File.WriteAllBytes(Path.Combine(dir, sampleName), pdf);
            }
        }

        [Fact]
        public void Renders_a_Pirnav_invoice_for_KINI_EduHub_as_a_tenant()
        {
            var pdf = new SubscriptionInvoicePdf().Render(Invoice("KINI EduHub", "ORG-0003", "PIR-2026-00002"), Issuer());
            AssertPdf(pdf, "sample-invoice-kini-eduhub.pdf");
        }

        [Fact]
        public void Renders_for_another_tenant_with_discount_and_GST()
        {
            var invoice = Invoice("Test Institute B", "ORG-0007", "PIR-2026-00003", i =>
            {
                i.PlanName = "Professional"; i.BillingCycle = BillingCycle.Annual;
                i.PeriodEnd = new DateTime(2027, 11, 26);
                i.BaseAmount = 19999m; i.DiscountAmount = 2000m;
                i.TaxLabel = "GST"; i.TaxPercent = 18m; i.TaxAmount = 3239.82m; i.TotalAmount = 21238.82m;
                i.BuyerGstNumber = "29ABCDE1234F1Z5"; i.SellerGstNumber = "29PIRNV1234A1Z9";
            });
            AssertPdf(new SubscriptionInvoicePdf().Render(invoice, Issuer()), "sample-invoice-test-institute-b.pdf");
        }

        [Fact]
        public void Renders_without_settings_logo_contacts_or_payment_details()
        {
            // A brand-new tenant, no Pirnav settings saved yet, an invoice with only the required snapshot fields.
            var invoice = Invoice("New Institute", null!, "PIR-2026-00004", i =>
            {
                i.BuyerCode = null; i.BuyerAddress = null; i.BuyerEmail = null; i.PaymentReference = null; i.Order = null; i.Payment = null;
            });
            AssertPdf(new SubscriptionInvoicePdf().Render(invoice), "sample-invoice-minimal.pdf");
        }

        [Fact]
        public void A_broken_logo_file_falls_back_to_the_wordmark()
        {
            var pdf = new SubscriptionInvoicePdf().Render(Invoice("Test Institute A", "ORG-0005", "PIR-2026-00005"),
                new InvoiceIssuer(Logo: Encoding.ASCII.GetBytes("not an image")));
            AssertPdf(pdf, "sample-invoice-wordmark.pdf");
        }
    }
}
