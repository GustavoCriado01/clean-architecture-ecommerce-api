using Store.Application.Common;

namespace Store.UnitTests.Application.Common;

public class StorageKeysTests
{
    [Fact]
    public void ProductImage_UsesStandardLayoutAndWebpExtension()
    {
        var productId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        var imageId = Guid.Parse("22222222-2222-2222-2222-222222222222");

        StorageKeys.ProductImage(productId, imageId)
            .Should().Be("product-images/11111111-1111-1111-1111-111111111111/22222222-2222-2222-2222-222222222222.webp");

        StorageKeys.ProductImageThumbnail(productId, imageId)
            .Should().Be("product-images/11111111-1111-1111-1111-111111111111/22222222-2222-2222-2222-222222222222-thumb.webp");
    }

    [Fact]
    public void StoreAndEmailAssets_FollowConvention()
    {
        StorageKeys.StoreAsset("logo").Should().Be("store-assets/logo.webp");
        StorageKeys.EmailAsset("order-confirmed").Should().Be("email-assets/order-confirmed.webp");
    }
}
