/*
 * Licensed to the Apache Software Foundation (ASF) under one
 * or more contributor license agreements.  See the NOTICE file
 * distributed with this work for additional information
 * regarding copyright ownership.  The ASF licenses this file
 * to you under the Apache License, Version 2.0 (the
 * "License"); you may not use this file except in compliance
 * with the License.  You may obtain a copy of the License at
 * 
 *   http://www.apache.org/licenses/LICENSE-2.0
 * 
 * Unless required by applicable law or agreed to in writing,
 * software distributed under the License is distributed on an
 * "AS IS" BASIS, WITHOUT WARRANTIES OR CONDITIONS OF ANY
 * KIND, either express or implied.  See the License for the
 * specific language governing permissions and limitations
 * under the License.
 */
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace s2industries.ZUGFeRD
{
    /// <summary>
    /// Base class for reference documents of all kinds.
    /// </summary>
    public class BaseReferencedDocument
    {
        /// <summary>
        /// The identifier of the tendering or batch the invoice refers to, or an identifier for an object 
        /// given by the seller the invoice refers to, or an identifier of the documents substantiating the invoice.
        /// </summary>
        public string ID { get; set; }


        /// <summary>
        /// Bestelldatum / Lieferdatum
        /// </summary>
        public DateTime? IssueDateTime { get; set; }


        /// <summary>
        /// HR-BT-3 - Optional note/description about the referenced (previously issued) document.
        /// The Croatian CIUS-2025 + ext-2025 profile uses it on the previous invoice reference
        /// (cac:BillingReference/cac:InvoiceDocumentReference/cbc:DocumentDescription), for example
        /// to show the breakdown of the prepayment invoice deducted on a final invoice:
        /// "Plaćeno po računu za predujam: (1-P1-1)\nOsnovica PDV 25%: 100.00 EUR\nPDV 25%: 25.00 EUR\nUkupno predujam: 125.00 EUR".
        /// </summary>
        public string Description { get; set; }
    }
}
