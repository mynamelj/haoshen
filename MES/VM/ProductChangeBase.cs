using MES.Manager;
using Settings;
using PropertyChanged;
using System.Collections.ObjectModel;
using System.Windows.Input;

namespace MES.VM
{
    [AddINotifyPropertyChangedInterface]
    public class ProductChangeBase
    {
        public ProductChangeBase()
        {
            productTypes = SetHelper.products;
            ProductType = SetHelper.NowProduct;
            SetHelper.dataManager.ChangeParamsAction += (product) =>
            {
                //productTypes = SetHelper.ReadSys<ObservableCollection<ProductTypeModel>>(SetHelper.productpath);
                SetHelper.NowProduct = product;
                ProductType = productTypes.FirstOrDefault(x => x.ProductID == product.ProductID);
                //ProductID = productTypes.IndexOf(ProductType);
                GetParams(product);
            };
        }
        public ObservableCollection<ProductType> productTypes { get; set; } = new ObservableCollection<ProductType>();

        public int ProductID { get; set; } = 0;
        public ProductType ProductType { get; set; } = new ProductType();

        public virtual void GetParams(ProductType productType) { }

        public ICommand ProductTypeChange => new RelayCommand<ProductType>((product) =>
        {
            //ProductType = product;
            GetParams(product);
        });
    }
}
