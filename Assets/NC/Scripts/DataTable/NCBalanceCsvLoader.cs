using System.Globalization;
using System.Reflection;
using UnityEngine;

// Data_Table.csv의 "Unity 필드명" 열과 같은 이름의 NCBalance 변수에 "값"을 넣어 준다.
//   playerMaxHp      → balance.playerMaxHp
//   basic.hp         → balance.basic.hp   (점(.)이 있으면 안쪽 변수까지 찾아 들어감)
// 사용: NCBalanceCsvLoader.Apply(balance);
public static class NCBalanceCsvLoader
{
    const BindingFlags Flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

    public static void Apply(object balance, string fileName = "Data_Table")
    {
        var rows = SimpleCsvReader.Read(fileName);
        int applied = 0;

        foreach (var row in rows)
        {
            if (row.TryGetValue("Unity 필드명", out string path) == false) continue;
            if (row.TryGetValue("값", out string value) == false) continue;
            if (string.IsNullOrEmpty(path)) continue;

            if (SetPath(balance, path.Split('.'), 0, value))
            {
                applied++;
            }
        }

        if (rows.Count > 0 && applied == 0)
        {
            Debug.LogError("CSV에서 값을 하나도 못 넣었습니다. CSV를 'CSV UTF-8'로 저장했는지 확인하세요.");
        }
        else
        {
            Debug.Log($"Data_Table: {applied}개 값 적용");
        }
    }

    // 성공하면 true. struct 안의 값도 바뀌도록 바꾼 값을 다시 넣어 준다.
    static bool SetPath(object obj, string[] parts, int index, string value)
    {
        FieldInfo field = obj.GetType().GetField(parts[index], Flags);
        if (field == null)
        {
            Debug.LogError($"[Data_Table] NCBalance에 '{string.Join(".", parts)}' 변수가 없습니다. CSV의 'Unity 필드명'을 확인하세요(이 행은 적용되지 않음).");
            return false;
        }

        if (index == parts.Length - 1)
        {
            if (TryConvert(value, field.FieldType, out object converted) == false)
            {
                Debug.LogError($"[Data_Table] '{string.Join(".", parts)}' 값 '{value}'를 {field.FieldType.Name}(으)로 바꿀 수 없습니다.");
                return false;
            }

            field.SetValue(obj, converted);
            return true;
        }

        object child = field.GetValue(obj);
        if (child == null)
        {
            Debug.LogWarning($"'{parts[index]}'가 비어 있습니다(null).");
            return false;
        }

        bool ok = SetPath(child, parts, index + 1, value);
        field.SetValue(obj, child);
        return ok;
    }

    static bool TryConvert(string text, System.Type type, out object result)
    {
        result = null;
        if (float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float f) == false)
        {
            return false;
        }

        if (type == typeof(float)) { result = f; return true; }
        if (type == typeof(int)) { result = Mathf.RoundToInt(f); return true; }
        if (type == typeof(double)) { result = (double)f; return true; }
        return false;
    }
}