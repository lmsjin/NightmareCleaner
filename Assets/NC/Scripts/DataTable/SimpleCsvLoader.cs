using System.Collections.Generic;
using UnityEngine;

// 구글에서 가져온 버전과 내용은 같고, MonoBehaviour → static class로만 바꿈.
// (오브젝트에 붙이지 않고 SimpleCsvReader.Read("파일명") 으로 바로 부를 수 있게)
public static class SimpleCsvReader
{
    public static List<Dictionary<string, string>> Read(string fileName)
    {
        var result = new List<Dictionary<string, string>>();
        TextAsset csvFile = Resources.Load<TextAsset>(fileName);

        if (csvFile == null)
        {
            Debug.LogError($"CSV 파일을 찾을 수 없습니다: {fileName}");
            return result;
        }

        string[] lines = csvFile.text.Split(new[] { "\r\n", "\n" }, System.StringSplitOptions.RemoveEmptyEntries);
        if (lines.Length < 2) return result;

        string[] headers = lines[0].Split(',');

        for (int i = 1; i < lines.Length; i++)
        {
            string[] values = lines[i].Split(',');
            var row = new Dictionary<string, string>();

            for (int j = 0; j < headers.Length && j < values.Length; j++)
            {
                row[headers[j].Trim().Trim('?')] = values[j].Trim();
            }

            result.Add(row);
        }

        return result;
    }
}
