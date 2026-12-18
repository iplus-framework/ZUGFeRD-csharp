using System;
using System.Globalization;
using System.IO;
using System.Xml;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace s2industries.ZUGFeRD.Test
{
    [TestClass]
    public class HRInvoiceTests : TestBase
    {
        private const string CbcNamespace = "urn:oasis:names:specification:ubl:schema:xsd:CommonBasicComponents-2";
        private const string CacNamespace = "urn:oasis:names:specification:ubl:schema:xsd:CommonAggregateComponents-2";

        private static XmlDocument LoadSavedDocument(InvoiceDescriptor desc, out XmlNamespaceManager nsmgr)
        {
            MemoryStream ms = new MemoryStream();
            desc.Save(ms, ZUGFeRDVersion.Version23, Profile.HRInvoice, ZUGFeRDFormats.UBL);
            ms.Position = 0;

            XmlDocument doc = new XmlDocument();
            doc.Load(ms);

            nsmgr = new XmlNamespaceManager(doc.NameTable);
            nsmgr.AddNamespace("cbc", CbcNamespace);
            nsmgr.AddNamespace("cac", CacNamespace);
            return doc;
        }

        private static void SetDefaultParties(InvoiceDescriptor desc)
        {
            desc.SetSeller(
                name: "Test Seller Ltd.",
                postcode: "10000",
                city: "Zagreb",
                street: "Ilica 1",
                country: CountryCodes.HR,
                id: "9934:12345678901",
                description: "Test Seller Ltd."
            );

            desc.SetBuyer(
                name: "Test Buyer Ltd.",
                postcode: "10000",
                city: "Zagreb",
                street: "Ilica 2",
                country: CountryCodes.HR,
                id: "9934:12345678902"
            );
        }

        [TestMethod]
        public void TestHROperatorExtensions()
        {
            InvoiceDescriptor desc = InvoiceDescriptor.CreateInvoice("TEST-001", System.DateTime.Now, CurrencyCodes.EUR);
            desc.Type = InvoiceType.Invoice;
            SetDefaultParties(desc);

            XmlDocument doc = LoadSavedDocument(desc, out XmlNamespaceManager nsmgr);

            XmlNode accountingSupplierParty = doc.SelectSingleNode("//cac:AccountingSupplierParty", nsmgr);
            Assert.IsNotNull(accountingSupplierParty, "AccountingSupplierParty should be present");
        }

        [TestMethod]
        public void TestCreditNoteGeneratesCreditNoteRoot()
        {
            InvoiceDescriptor desc = InvoiceDescriptor.CreateInvoice("TEST-CN-001", System.DateTime.Now, CurrencyCodes.EUR);
            desc.Type = InvoiceType.CreditNote; // 381
            SetDefaultParties(desc);

            XmlDocument doc = LoadSavedDocument(desc, out XmlNamespaceManager nsmgr);

            Assert.AreEqual("CreditNote", doc.DocumentElement.LocalName, "Root element should be CreditNote for type 381");

            // note: the elements are namespace-prefixed (cbc:...), so the namespace XPath is used
            Assert.IsNull(doc.SelectSingleNode("//cbc:InvoiceTypeCode", nsmgr), "Should not have InvoiceTypeCode");
            XmlNode creditNoteTypeCode = doc.SelectSingleNode("//cbc:CreditNoteTypeCode", nsmgr);
            Assert.IsNotNull(creditNoteTypeCode, "Should have CreditNoteTypeCode");
            Assert.AreEqual("381", creditNoteTypeCode.InnerText);
        }

        /// <summary>
        /// Final invoice (380/P1) that deducts the prepayment invoice (386/P4):
        /// - BT-113 PrepaidAmount and BT-115 PayableAmount (BR-CO-16)
        /// - HR-BT-3 DocumentDescription in the BillingReference (payment note with VAT breakdown)
        /// </summary>
        [TestMethod]
        public void TestPrepaymentFinalInvoiceWritesPrepaidAmountAndDocumentDescription()
        {
            InvoiceDescriptor desc = InvoiceDescriptor.CreateInvoice("1-P1-2", new DateTime(2025, 5, 15), CurrencyCodes.EUR);
            desc.Type = InvoiceType.Invoice; // 380
            desc.BusinessProcessType = BusinessProcessType.OrderBasedOnContract; // P1
            SetDefaultParties(desc);

            desc.AddTradeLineItem(
                name: "Delivery",
                billedQuantity: 2m,
                unitCode: QuantityCodes.H87,
                netUnitPrice: 100m,
                grossUnitPrice: 125m,
                categoryCode: TaxCategoryCodes.S,
                taxPercent: 25.0m,
                taxType: TaxTypes.VAT);

            desc.AddApplicableTradeTax(200m, 25m, 50m, TaxTypes.VAT, TaxCategoryCodes.S);
            desc.LineTotalAmount = 200m;
            desc.TaxBasisAmount = 200m;
            desc.TaxTotalAmount = 50m;
            desc.GrandTotalAmount = 250m;
            desc.TotalPrepaidAmount = 125m;
            desc.DuePayableAmount = 125m;

            string description = "Plaćeno po računu za predujam: (1-P1-1)\nOsnovica PDV 25%: 100.00 EUR\nPDV 25%: 25.00 EUR\nUkupno predujam: 125.00 EUR";
            desc.AddInvoiceReferencedDocument("1-P1-1", new DateTime(2025, 5, 1), null, description);

            XmlDocument doc = LoadSavedDocument(desc, out XmlNamespaceManager nsmgr);

            Assert.AreEqual("Invoice", doc.DocumentElement.LocalName);
            Assert.AreEqual("380", doc.SelectSingleNode("//cbc:InvoiceTypeCode", nsmgr).InnerText);
            Assert.AreEqual("P1", doc.SelectSingleNode("//cbc:ProfileID", nsmgr).InnerText);

            // BT-113 PrepaidAmount and BT-115 PayableAmount (BR-CO-16)
            XmlNode legalMonetaryTotal = doc.SelectSingleNode("//cac:LegalMonetaryTotal", nsmgr);
            Assert.IsNotNull(legalMonetaryTotal);
            decimal prepaidAmount = decimal.Parse(legalMonetaryTotal.SelectSingleNode("cbc:PrepaidAmount", nsmgr).InnerText, CultureInfo.InvariantCulture);
            Assert.AreEqual(125m, prepaidAmount);
            decimal payableAmount = decimal.Parse(legalMonetaryTotal.SelectSingleNode("cbc:PayableAmount", nsmgr).InnerText, CultureInfo.InvariantCulture);
            Assert.AreEqual(125m, payableAmount);
            decimal taxInclusiveAmount = decimal.Parse(legalMonetaryTotal.SelectSingleNode("cbc:TaxInclusiveAmount", nsmgr).InnerText, CultureInfo.InvariantCulture);
            Assert.AreEqual(250m, taxInclusiveAmount);

            // BT-25 BillingReference and HR-BT-3 DocumentDescription
            XmlNode invoiceDocumentReference = doc.SelectSingleNode("//cac:BillingReference/cac:InvoiceDocumentReference", nsmgr);
            Assert.IsNotNull(invoiceDocumentReference, "BillingReference/InvoiceDocumentReference should be present");
            Assert.AreEqual("1-P1-1", invoiceDocumentReference.SelectSingleNode("cbc:ID", nsmgr).InnerText);
            Assert.AreEqual("2025-05-01", invoiceDocumentReference.SelectSingleNode("cbc:IssueDate", nsmgr).InnerText);

            XmlNode documentDescription = invoiceDocumentReference.SelectSingleNode("cbc:DocumentDescription", nsmgr);
            Assert.IsNotNull(documentDescription, "HR-BT-3 DocumentDescription should be present");
            string[] lines = documentDescription.InnerText.Replace("\r\n", "\n").Split('\n');
            Assert.AreEqual(4, lines.Length);
            Assert.AreEqual("Plaćeno po računu za predujam: (1-P1-1)", lines[0]);
            Assert.AreEqual("Osnovica PDV 25%: 100.00 EUR", lines[1]);
            Assert.AreEqual("PDV 25%: 25.00 EUR", lines[2]);
            Assert.AreEqual("Ukupno predujam: 125.00 EUR", lines[3]);
        }

        /// <summary>
        /// Negative storno of a prepayment invoice ("Storno računa za predujam - negativni račun"):
        /// InvoiceType.Correction (384) + business process type P10 with negative quantities and amounts,
        /// positive unit price, referencing the prepayment invoice.
        /// </summary>
        [TestMethod]
        public void TestNegativeCorrectionInvoiceWritesNegativeAmounts()
        {
            InvoiceDescriptor desc = InvoiceDescriptor.CreateInvoice("1-P1-1-S", new DateTime(2025, 5, 20), CurrencyCodes.EUR);
            desc.Type = InvoiceType.Correction; // 384
            desc.BusinessProcessType = BusinessProcessType.CorrectiveInvoicing; // P10
            SetDefaultParties(desc);

            desc.AddTradeLineItem(
                name: "Prepayment reversal",
                billedQuantity: -1m,
                unitCode: QuantityCodes.H87,
                netUnitPrice: 100m,
                grossUnitPrice: 125m,
                categoryCode: TaxCategoryCodes.S,
                taxPercent: 25.0m,
                taxType: TaxTypes.VAT);

            desc.AddApplicableTradeTax(-100m, 25m, -25m, TaxTypes.VAT, TaxCategoryCodes.S);
            desc.LineTotalAmount = -100m;
            desc.TaxBasisAmount = -100m;
            desc.TaxTotalAmount = -25m;
            desc.GrandTotalAmount = -125m;
            desc.DuePayableAmount = -125m;
            desc.AddInvoiceReferencedDocument("1-P1-1", new DateTime(2025, 5, 1));

            XmlDocument doc = LoadSavedDocument(desc, out XmlNamespaceManager nsmgr);

            Assert.AreEqual("Invoice", doc.DocumentElement.LocalName, "Type 384 is written as an Invoice with InvoiceTypeCode 384");
            Assert.AreEqual("384", doc.SelectSingleNode("//cbc:InvoiceTypeCode", nsmgr).InnerText);
            Assert.AreEqual("P10", doc.SelectSingleNode("//cbc:ProfileID", nsmgr).InnerText);

            XmlNode legalMonetaryTotal = doc.SelectSingleNode("//cac:LegalMonetaryTotal", nsmgr);
            Assert.AreEqual(-100m, decimal.Parse(legalMonetaryTotal.SelectSingleNode("cbc:LineExtensionAmount", nsmgr).InnerText, CultureInfo.InvariantCulture));
            Assert.AreEqual(-100m, decimal.Parse(legalMonetaryTotal.SelectSingleNode("cbc:TaxExclusiveAmount", nsmgr).InnerText, CultureInfo.InvariantCulture));
            Assert.AreEqual(-125m, decimal.Parse(legalMonetaryTotal.SelectSingleNode("cbc:TaxInclusiveAmount", nsmgr).InnerText, CultureInfo.InvariantCulture));
            Assert.AreEqual(-125m, decimal.Parse(legalMonetaryTotal.SelectSingleNode("cbc:PayableAmount", nsmgr).InnerText, CultureInfo.InvariantCulture));

            XmlNode taxSubtotal = doc.SelectSingleNode("//cac:TaxTotal/cac:TaxSubtotal", nsmgr);
            Assert.IsNotNull(taxSubtotal);
            Assert.AreEqual(-100m, decimal.Parse(taxSubtotal.SelectSingleNode("cbc:TaxableAmount", nsmgr).InnerText, CultureInfo.InvariantCulture));
            Assert.AreEqual(-25m, decimal.Parse(taxSubtotal.SelectSingleNode("cbc:TaxAmount", nsmgr).InnerText, CultureInfo.InvariantCulture));

            // the unit price stays positive; the negative quantity reverses the line
            XmlNode invoiceLine = doc.SelectSingleNode("//cac:InvoiceLine", nsmgr);
            Assert.IsNotNull(invoiceLine);
            Assert.AreEqual(-1m, decimal.Parse(invoiceLine.SelectSingleNode("cbc:InvoicedQuantity", nsmgr).InnerText, CultureInfo.InvariantCulture));
            Assert.AreEqual(100m, decimal.Parse(invoiceLine.SelectSingleNode("cac:Price/cbc:PriceAmount", nsmgr).InnerText, CultureInfo.InvariantCulture));

            // BillingReference to the prepayment invoice
            XmlNode invoiceDocumentReference = doc.SelectSingleNode("//cac:BillingReference/cac:InvoiceDocumentReference", nsmgr);
            Assert.IsNotNull(invoiceDocumentReference);
            Assert.AreEqual("1-P1-1", invoiceDocumentReference.SelectSingleNode("cbc:ID", nsmgr).InnerText);
        }
    }
}
