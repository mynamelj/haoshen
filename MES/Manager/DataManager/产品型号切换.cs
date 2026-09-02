using Global;
using Hal;
using Mes.Request;
using Mes.Response;
using MES.Comm;
using MES.View;
using MES.VM;
using Newtonsoft.Json;
using S7.Net.Types;
using Settings;
using System.Collections;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using static MES.Extension;
using DateTime = System.DateTime;

namespace MES.Manager
{
    public partial class DataManager
    {
        /// <summary>
        /// 产品型号切换  触摸屏点击切型→软件请求MES→MES返回产品型号→软件切换型号→发送产品型号到PLC→PLC切型
        /// </summary>
        /// <param name="Number"></param>
        /// <returns></returns>
        public async void ChangeProductType(int ProductType, int Number)
        //public  void ChangeProductType(int ProductType, int Number)

        {
            
            var Type = SetHelper.GetProductType(ProductType);
            if (Type == null)
            {
                Constant.ListMesMessage.ShowInfoQueue($"未找到产品型号为{ProductType}的型号，切换失败，请检查是否配置", true, EnumLogType.log.ToString(), true);
                return;
            }
            ObservableCollection<MaterailModel> materails = SetHelper.ReadSys<ObservableCollection<MaterailModel>>(SetHelper.materialpath);

            #region 型号切换时,检查批追物料

            if (!SetHelper.IsFirstStart && SetHelper.NowProduct.ProductID != ProductType && materails != null)
            {
                foreach (var item in materails)
                {
                    if (item.GlueCode == "")
                    {
                        continue;
                    }

                    string stationName = item.LocationNo;
                    Thread.Sleep(200);
                    int stationNumber = SetHelper.StationNumber.numberGroups.FirstOrDefault(x => x.Name == stationName).Number - 1;

                    var result = await SetHelper.mesManager.CompSNChange(item.GlueCode.GetCompSNChangeModel(stationNumber), stationNumber);

                    if (result.Item1 == 1)
                    {
                        Constant.ListMesMessage.ShowInfoQueue($"批追物料校验一致");
                    }
                    else if (result.Item1 == 2)
                    {
                        Constant.ListMesMessage.ShowInfoQueue($"批追物料{item.GlueCode}校验不一致:{result.Item2}");

                        var offlineResult = await SetHelper.mesManager.CompSNOffline(item.GlueCode.GetCompSNOffline(stationNumber, item.LightNumber), stationNumber);
                        if (offlineResult.Item1)
                        {
                            Constant.ListMesMessage.ShowInfoQueue($"批追物料{item.GlueCode}下料成功");
                            MaterialOfflineAction(item.GlueCode);
                        }
                        else
                        {
                            Constant.ListMesMessage.ShowInfoQueue($"批追物料{item.GlueCode}下料失败,请手动下料");
                        }
                    }
                    else
                    {
                        Constant.ListMesMessage.ShowInfoQueue($"批追物料校验接口调用异常，请检查网络。");
                    }
                }
            }

            #endregion 型号切换时,检查批追物料

            SetHelper.InitializedSetting(ProductType);
            SetHelper.StartOk = true;

            ChangeParamsAction(Type);
            FormulaSend();
            GetStatusInfo();
            SetHelper.IsFirstStart = false;
        }

        /// <summary>
        /// 发送配方
        /// </summary>
        /// <returns></returns>
        public bool FormulaSend()
        {
            try
            {
                //发送给PLC，让PLC切型

                #region 发送配方数据到PLC

                if (!SetHelper.siemens.DicDataItems.ContainsKey(PLCGroupName.FormulaGroup.ToString())) return false;
                var dic = SetHelper.siemens.DicDataItems[PLCGroupName.FormulaGroup.ToString()].ToDictionary(it => it.Key, it => it.Value);//<TagName,DataItem>

                if (dic.Count > 0)
                {
                    List<string> TagNameList = dic.Keys.ToList();
                    var dataItems = dic.Select(x => x.Value).ToArray();
                    List<object> dataValues = new List<object>();
                    foreach (var item in TagNameList)
                    {
                        dataValues.Add(SetHelper.siemens.FormulaData[item]);
                    }

                    if (!SetHelper.siemens.WriteItems(dataItems, dataValues.ToArray()))
                    {
                        Constant.ListPLCMessage.ShowInfoQueue($"写入配方数据失败！");
                    }
                    else
                    {
                        for (int i = 0; i < dataItems.Length; i++)
                        {
                            Constant.ListPLCMessage.ShowInfoQueue($"{TagNameList[i]}写{dataValues[i]}完成");
                        }
                        Constant.ListPLCMessage.ShowInfoQueue($"写入配方数据成功！");
                        return true;
                    }
                }

                #endregion 发送配方数据到PLC
            }
            catch (Exception ex)
            {
                Constant.ListPLCMessage.ShowInfoQueue(ex.ToString());
            }
            return false;
        }
    }
}