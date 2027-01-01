using Microsoft.Win32;
using System.IO;

namespace CakePet.Windows;

internal static class HomePalette
{
    public const string Variable="CAKEPET_HOME_PALETTE";
    public static readonly (string Main,string Night,string From,string To)[] Pool=[
        ("A43D16","FFAB78","FFDBA5","FFD5E5"), // 蜜桃奶油
        ("A02F58","FFA8C9","FFCBE0","FFF1DA"), // 草莓牛奶
        ("714197","DBB1FF","DBCBFF","FFD7ED"), // 葡萄软糖
        ("165B88","8DCEFF","B8DDFF","C2F4DF"), // 晴空汽水
        ("854C11","FFD37C","FFEBAC","FFD5B6"), // 香草布丁
        ("9A4110","FFB982","FFD1A5","CDE7FF"), // 橘子汽水
        ("426327","B7DE89","D0E9B8","FFF0B9"), // 抹茶拿铁
        ("464F99","B1BCFF","CBD9FF","E5CCFF"), // 蓝莓奶昔
        ("A03B2A","FFAE95","FFC9A9","E6D0FF"), // 落日棉花糖
        ("943D68","FFADD6","FFD1E7","C4EDFF")];// 樱花苏打

    public static int Choose()
    {
        const string path=@"HKEY_CURRENT_USER\Software\CakePet";
        int index=Random.Shared.Next(Pool.Length);
        try
        {
            if(Registry.GetValue(path,"LastHomePalette",-1) is int last&&last==index)
                index=(index+Random.Shared.Next(1,Pool.Length))%Pool.Length;
            Registry.SetValue(path,"LastHomePalette",index);
        }
        catch(Exception e) when(e is UnauthorizedAccessException or IOException or System.Security.SecurityException){}
        return index;
    }
}
