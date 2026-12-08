using System.Text.Json;
using System.Text.Json.Serialization;
using AceRental.Application.Equipments.Command;
using AceRental.Application.Services.Command;
using AceRental.Domain.Enum;

namespace AceRental.Tests
{
    // Reproduit la désérialisation du corps des requêtes par ASP.NET Core (options JSON « Web »).
    public class EnumJsonBindingTests
    {
        private const string EquipmentPayload = """
            {
              "reference": "M32R",
              "name": "Midas M32R",
              "description": "Console",
              "dailyPriceHT": 120,
              "purchasePriceTTC": 0,
              "newPurchasePriceTTC": 2500,
              "totalStock": 1,
              "category": "Son",
              "presentation": "ignoré",
              "images": []
            }
            """;

        private static JsonSerializerOptions ApiOptions()
        {
            var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
            options.Converters.Add(new JsonStringEnumConverter());
            return options;
        }

        [Fact]
        public void WithoutStringEnumConverter_TextCategoryCannotBeRead()
        {
            Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<CreateEquipmentCommand>(
                EquipmentPayload, new JsonSerializerOptions(JsonSerializerDefaults.Web)));
        }

        [Fact]
        public void CreateEquipment_TextCategory_IsRead()
        {
            var command = JsonSerializer.Deserialize<CreateEquipmentCommand>(EquipmentPayload, ApiOptions());

            Assert.NotNull(command);
            Assert.Equal(EquipmentCategory.Son, command.Category);
            Assert.Equal("M32R", command.Reference);
            Assert.Equal(120, command.DailyPriceHT);
            Assert.Equal(1, command.TotalStock);
        }

        [Fact]
        public void CreateEquipment_NumericCategory_IsStillRead()
        {
            var command = JsonSerializer.Deserialize<CreateEquipmentCommand>(
                EquipmentPayload.Replace("\"Son\"", "2"), ApiOptions());

            Assert.Equal(EquipmentCategory.Lumiere, command!.Category);
        }

        [Fact]
        public void Services_TextType_IsRead()
        {
            var create = JsonSerializer.Deserialize<CreateServiceCommand>(
                """{"reference":"LIV","name":"Livraison","type":"Transport","dailyPriceHT":45,"isDailyPrice":false}""",
                ApiOptions());
            var update = JsonSerializer.Deserialize<UpdateServiceCommand>("""{"type":"Repair"}""", ApiOptions());

            Assert.Equal(ServiceType.Transport, create!.Type);
            Assert.Equal(45, create.DailyPriceHT);
            Assert.Equal(ServiceType.Repair, update!.Type);
        }
    }
}
