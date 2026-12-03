import Foundation

/// LyleClip 能原样保存、再原样写回剪贴板的图片格式,按采集时的优先级排列。
///
/// 来源提供什么就存什么:剪贴板会把任何图片自动转换出一份 TIFF(未压缩,一张 JPEG 照片转出来要大十几倍,
/// 超过大小上限就整张被丢弃),所以 TIFF 排在最后,只在来源没有提供 PNG、JPEG 时才用。
enum ImageFormat: CaseIterable {
    case png, jpeg, tiff

    /// 剪贴板上的类型标识。
    var typeIdentifier: String {
        switch self {
        case .png: "public.png"
        case .jpeg: "public.jpeg"
        case .tiff: "public.tiff"
        }
    }

    /// 存盘文件的扩展名,同时用来在写回时认出格式。
    var fileExtension: String {
        switch self {
        case .png: "png"
        case .jpeg: "jpg"
        case .tiff: "tiff"
        }
    }

    init?(fileExtension: String) {
        guard let format = Self.allCases.first(where: { $0.fileExtension == fileExtension.lowercased() }) else { return nil }
        self = format
    }

    /// 按优先级取第一种有数据的格式。`data` 按类型标识读出剪贴板(或其他应用的历史记录)里对应的数据。
    static func firstAvailable(from data: (_ typeIdentifier: String) -> Data?) -> (data: Data, format: ImageFormat)? {
        for format in allCases {
            if let payload = data(format.typeIdentifier), !payload.isEmpty { return (payload, format) }
        }
        return nil
    }
}
