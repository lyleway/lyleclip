import Foundation

/// 图片文字识别(OCR)结果的存取:识别出的文字并入搜索列,让截图可以按图中文字搜到。
extension ClipStore {
    struct PendingImage: Equatable {
        let id: Int64
        let url: URL
    }

    /// 还没识别过的图片,最新的优先(用户最可能马上搜到的是刚复制的)。
    func imagesAwaitingRecognition(limit: Int) throws -> [PendingImage] {
        try db.query(
            "SELECT id, image_file FROM clips WHERE kind = 'image' AND ocr_text IS NULL AND image_file IS NOT NULL ORDER BY date DESC, id DESC LIMIT ?",
            [.int(Int64(limit))]
        ) { row in
            PendingImage(id: row.int(0), url: imagesDirectory.appendingPathComponent(row.text(1) ?? ""))
        }
    }

    /// 让所有已识别的图片重新排队,返回重新排队的张数。
    /// 旧的识别文字留在搜索列里,新结果写入时才替换:重新识别完成之前,按旧文字仍然搜得到。
    @discardableResult
    func requeueRecognizedImages() throws -> Int {
        try db.execute("UPDATE clips SET ocr_text = NULL WHERE kind = 'image' AND ocr_text IS NOT NULL AND image_file IS NOT NULL")
        return db.changes
    }

    /// 图片识别出的文字(含二维码、条码的内容)。还没识别过或不是图片返回 nil,识别过但什么也没有是空串。
    func recognizedText(of id: Int64) throws -> String? {
        try db.query("SELECT ocr_text FROM clips WHERE id = ? AND kind = 'image'", [.int(id)]) { $0.text(0) }.first ?? nil
    }

    /// 记录识别结果;空串表示这张图识别过但没有文字,以免反复识别。条目已被删除时什么也不做。
    func setRecognizedText(_ text: String, for id: Int64) throws {
        let row = try db.query("SELECT content, title FROM clips WHERE id = ?", [.int(id)]) {
            (content: $0.text(0) ?? "", title: $0.text(1))
        }.first
        guard let row else { return }
        try db.execute(
            "UPDATE clips SET ocr_text = ?, search_text = ? WHERE id = ?",
            [.text(text), .text(Self.searchText(content: row.content, title: row.title, recognizedText: text)), .int(id)]
        )
        notifyChange()
    }
}
