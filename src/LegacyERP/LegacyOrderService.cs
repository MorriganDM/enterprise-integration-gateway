using System;
using System.Collections.Generic;
using System.Globalization;
using System.ServiceModel;
using System.Text.RegularExpressions;

namespace EnterpriseIntegrationGateway.LegacyERP
{
    [ServiceBehavior(
        InstanceContextMode = InstanceContextMode.PerCall,
        IncludeExceptionDetailInFaults = false)]
    public sealed class LegacyOrderService : ILegacyOrderService
    {
        private const decimal SqlDecimal19Scale4Maximum = 999999999999999.9999m;

        private static readonly Regex ExternalIdPattern = new Regex(
            @"\A[A-Za-z0-9-]{1,50}\z",
            RegexOptions.CultureInvariant | RegexOptions.Compiled);

        private static readonly IDictionary<string, LegacyOrder> Orders = CreateOrders();

        public GetOrderByExternalIdResponse GetOrderByExternalId(GetOrderByExternalIdRequest request)
        {
            string externalId = request == null ? null : request.ExternalId;
            string canonicalId = CanonicalizeExternalId(externalId);

            LegacyOrder order;
            if (!Orders.TryGetValue(canonicalId, out order))
            {
                throw new FaultException<OrderNotFoundFault>(
                    new OrderNotFoundFault { ExternalId = canonicalId },
                    new FaultReason("The requested order was not found."),
                    new FaultCode("Sender"),
                    SoapContract.OrderNotFoundAction);
            }

            return new GetOrderByExternalIdResponse(order);
        }

        private static string CanonicalizeExternalId(string externalId)
        {
            if (externalId == null)
            {
                throw new FaultException("ExternalId is required and must contain 1 to 50 ASCII letters, digits, or hyphens.");
            }

            string trimmed = externalId.Trim();
            if (!ExternalIdPattern.IsMatch(trimmed))
            {
                throw new FaultException("ExternalId is required and must contain 1 to 50 ASCII letters, digits, or hyphens.");
            }

            return trimmed.ToUpperInvariant();
        }

        private static IDictionary<string, LegacyOrder> CreateOrders()
        {
            var orders = new Dictionary<string, LegacyOrder>(StringComparer.Ordinal)
            {
                {
                    "SO-1001",
                    new LegacyOrder
                    {
                        ExternalId = "SO-1001",
                        CustomerName = "Example Retail Ltd",
                        OrderDate = UtcDate(2026, 12, 23, 14, 0, 0),
                        TotalAmount = 125.50m,
                        Items = new List<LegacyOrderItem>
                        {
                            NewItem("PROD-01", 2, 30.25m),
                            NewItem("PROD-02", 1, 65.00m)
                        }
                    }
                },
                {
                    "SO-1002",
                    new LegacyOrder
                    {
                        ExternalId = "SO-1002",
                        CustomerName = "Example Market Ltd",
                        OrderDate = UtcDate(2026, 12, 23, 15, 0, 0),
                        TotalAmount = 30.3750m,
                        Items = new List<LegacyOrderItem>
                        {
                            NewItem("PROD-03", 3, 10.1250m)
                        }
                    }
                },
                {
                    "SO-1003",
                    new LegacyOrder
                    {
                        ExternalId = "SO-1003",
                        CustomerName = "Example Supplies Ltd",
                        OrderDate = UtcDate(2026, 12, 23, 16, 0, 0),
                        TotalAmount = 4.50m,
                        Items = new List<LegacyOrderItem>
                        {
                            NewItem("PROD-04", 2, 0.00m),
                            NewItem("PROD-05", 1, 4.50m)
                        }
                    }
                }
            };

            foreach (KeyValuePair<string, LegacyOrder> entry in orders)
            {
                ValidateFixture(entry.Key, entry.Value);
            }

            return orders;
        }

        private static LegacyOrderItem NewItem(string productCode, int quantity, decimal unitPrice)
        {
            return new LegacyOrderItem
            {
                ProductCode = productCode,
                Quantity = quantity,
                UnitPrice = unitPrice
            };
        }

        private static DateTime UtcDate(int year, int month, int day, int hour, int minute, int second)
        {
            return DateTime.SpecifyKind(
                new DateTime(year, month, day, hour, minute, second),
                DateTimeKind.Utc);
        }

        private static void ValidateFixture(string key, LegacyOrder order)
        {
            if (!String.Equals(key, order.ExternalId, StringComparison.Ordinal) ||
                String.IsNullOrWhiteSpace(order.CustomerName) ||
                order.OrderDate.Kind != DateTimeKind.Utc ||
                order.Items == null ||
                order.Items.Count < 1 ||
                order.Items.Count > 100)
            {
                throw new InvalidOperationException("The synthetic order fixture is invalid.");
            }

            if (!IsSqlDecimal19Scale4(order.TotalAmount))
            {
                throw new InvalidOperationException("The synthetic order fixture total is outside DECIMAL(19,4).");
            }

            decimal calculatedTotal = 0m;
            foreach (LegacyOrderItem item in order.Items)
            {
                if (String.IsNullOrWhiteSpace(item.ProductCode) ||
                    item.Quantity < 1 ||
                    !IsSqlDecimal19Scale4(item.UnitPrice))
                {
                    throw new InvalidOperationException("The synthetic order fixture contains an invalid item.");
                }

                try
                {
                    calculatedTotal += item.Quantity * item.UnitPrice;
                }
                catch (OverflowException)
                {
                    throw new InvalidOperationException("The synthetic order fixture total overflowed DECIMAL arithmetic.");
                }

                if (calculatedTotal > SqlDecimal19Scale4Maximum)
                {
                    throw new InvalidOperationException("The synthetic order fixture total is outside DECIMAL(19,4).");
                }
            }

            if (calculatedTotal != order.TotalAmount)
            {
                throw new InvalidOperationException("The synthetic order fixture total is inconsistent.");
            }
        }

        private static bool IsSqlDecimal19Scale4(decimal value)
        {
            if (value < 0m || value > SqlDecimal19Scale4Maximum)
            {
                return false;
            }

            try
            {
                return Decimal.Round(value, 4, MidpointRounding.ToEven) == value;
            }
            catch (OverflowException)
            {
                return false;
            }
        }
    }
}
