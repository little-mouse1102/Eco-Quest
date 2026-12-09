namespace EcoQuest
{
    /// <summary>
    /// Garbage classification from document section 2.2, Table 3.
    /// </summary>
    public enum TrashCategory
    {
        Paper,               // 蓝色垃圾桶
        Plastic,             // 白色垃圾桶
        GlassFabricAluminum, // 绿色垃圾桶
        FoodAndOther,        // 黑色垃圾桶
        Hazardous            // 红色垃圾桶；Level 1 暂不使用
    }
}
