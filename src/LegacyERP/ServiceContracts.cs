using System.Collections.Generic;
using System.Runtime.Serialization;
using System.ServiceModel;

namespace EnterpriseIntegrationGateway.LegacyERP
{
    internal static class SoapContract
    {
        internal const string Namespace = "urn:eig:legacy:orders:v1";
        internal const string GetOrderAction = Namespace + "/GetOrderByExternalId";
        internal const string OrderNotFoundAction = GetOrderAction + "/OrderNotFound";
    }

    [ServiceContract(Name = "ILegacyOrderService", Namespace = SoapContract.Namespace)]
    public interface ILegacyOrderService
    {
        [OperationContract(
            Name = "GetOrderByExternalId",
            Action = SoapContract.GetOrderAction,
            ReplyAction = SoapContract.GetOrderAction + "Response")]
        [FaultContract(
            typeof(OrderNotFoundFault),
            Action = SoapContract.OrderNotFoundAction,
            Name = "OrderNotFound",
            Namespace = SoapContract.Namespace)]
        GetOrderByExternalIdResponse GetOrderByExternalId(GetOrderByExternalIdRequest request);
    }

    [MessageContract(
        IsWrapped = true,
        WrapperName = "GetOrderByExternalId",
        WrapperNamespace = SoapContract.Namespace)]
    public sealed class GetOrderByExternalIdRequest
    {
        [MessageBodyMember(
            Name = "ExternalId",
            Namespace = SoapContract.Namespace,
            Order = 0)]
        public string ExternalId { get; set; }
    }

    [MessageContract(
        IsWrapped = true,
        WrapperName = "GetOrderByExternalIdResponse",
        WrapperNamespace = SoapContract.Namespace)]
    public sealed class GetOrderByExternalIdResponse
    {
        public GetOrderByExternalIdResponse()
        {
        }

        public GetOrderByExternalIdResponse(LegacyOrder order)
        {
            Order = order;
        }

        [MessageBodyMember(
            Name = "Order",
            Namespace = SoapContract.Namespace,
            Order = 0)]
        public LegacyOrder Order { get; set; }
    }

    [DataContract(Name = "Order", Namespace = SoapContract.Namespace)]
    public sealed class LegacyOrder
    {
        [DataMember(Name = "ExternalId", Order = 0, IsRequired = true)]
        public string ExternalId { get; set; }

        [DataMember(Name = "CustomerName", Order = 1, IsRequired = true)]
        public string CustomerName { get; set; }

        [DataMember(Name = "OrderDate", Order = 2, IsRequired = true)]
        public System.DateTime OrderDate { get; set; }

        [DataMember(Name = "TotalAmount", Order = 3, IsRequired = true)]
        public decimal TotalAmount { get; set; }

        [DataMember(Name = "Items", Order = 4, IsRequired = true)]
        public List<LegacyOrderItem> Items { get; set; }
    }

    [DataContract(Name = "OrderItem", Namespace = SoapContract.Namespace)]
    public sealed class LegacyOrderItem
    {
        [DataMember(Name = "ProductCode", Order = 0, IsRequired = true)]
        public string ProductCode { get; set; }

        [DataMember(Name = "Quantity", Order = 1, IsRequired = true)]
        public int Quantity { get; set; }

        [DataMember(Name = "UnitPrice", Order = 2, IsRequired = true)]
        public decimal UnitPrice { get; set; }
    }

    [DataContract(Name = "OrderNotFound", Namespace = SoapContract.Namespace)]
    public sealed class OrderNotFoundFault
    {
        [DataMember(Name = "ExternalId", Order = 0, IsRequired = true)]
        public string ExternalId { get; set; }
    }
}
