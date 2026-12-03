import Foundation
import Testing

@Suite struct ClipStoreListOrderTests {
    private let base = Date(timeIntervalSince1970: 1_700_000_000)

    /// 三条按时间递增复制的内容,按乱序加入同一个手动列表。
    private struct Fixture {
        let store: ClipStore
        let list: ClipList
        let oldest: Int64
        let middle: Int64
        let newest: Int64

        func order() throws -> [Int64] { ids(try store.items(matching: ItemQuery(scope: .list(list)))) }
    }

    private func makeFixture() throws -> Fixture {
        let store = try makeStore()
        let oldest = try store.save(makeDraft("oldest", date: base))
        let middle = try store.save(makeDraft("middle", date: base + 10))
        let newest = try store.save(makeDraft("newest", date: base + 20))
        let list = try store.createList(name: "Steps", color: .blue)
        for id in [middle, newest, oldest] { try store.setMembership(clipID: id, listID: list.id, isMember: true) }
        return Fixture(store: store, list: list, oldest: oldest, middle: middle, newest: newest)
    }

    @Test func membersStartInDateOrderRegardlessOfTheOrderTheyWereAdded() throws {
        let f = try makeFixture()
        #expect(try f.order() == [f.newest, f.middle, f.oldest])
    }

    @Test func movingAnItemTakesTheTargetsPlaceAndKeepsTheRestInOrder() throws {
        let f = try makeFixture()

        try f.store.moveListItem(clipID: f.oldest, to: f.newest, in: f.list.id)
        #expect(try f.order() == [f.oldest, f.newest, f.middle])

        try f.store.moveListItem(clipID: f.oldest, to: f.middle, in: f.list.id)
        #expect(try f.order() == [f.newest, f.middle, f.oldest])
    }

    @Test func movingWithUnknownOrIdenticalItemsChangesNothing() throws {
        let f = try makeFixture()
        let outsider = try f.store.save(makeDraft("outsider"))

        try f.store.moveListItem(clipID: outsider, to: f.newest, in: f.list.id)
        try f.store.moveListItem(clipID: f.newest, to: outsider, in: f.list.id)
        try f.store.moveListItem(clipID: f.middle, to: f.middle, in: f.list.id)

        #expect(try f.order() == [f.newest, f.middle, f.oldest])
    }

    @Test func aMoveIsOneChangeNotification() throws {
        let f = try makeFixture()
        var notifications = 0
        f.store.onChange = { notifications += 1 }

        try f.store.moveListItem(clipID: f.oldest, to: f.newest, in: f.list.id)

        #expect(notifications == 1)
    }

    @Test func itemsAddedAfterArrangingAppearAboveTheArrangement() throws {
        let f = try makeFixture()
        try f.store.moveListItem(clipID: f.oldest, to: f.newest, in: f.list.id)
        let older = try f.store.save(makeDraft("older than everything", date: base - 500))
        let newer = try f.store.save(makeDraft("newer than everything", date: base + 500))

        try f.store.setMembership(clipID: older, listID: f.list.id, isMember: true)
        try f.store.setMembership(clipID: newer, listID: f.list.id, isMember: true)

        #expect(try f.order() == [newer, older, f.oldest, f.newest, f.middle])
    }

    @Test func sortingByTimeDiscardsTheManualArrangement() throws {
        let f = try makeFixture()
        try f.store.moveListItem(clipID: f.oldest, to: f.newest, in: f.list.id)

        try f.store.sortListByDate(id: f.list.id)

        #expect(try f.order() == [f.newest, f.middle, f.oldest])
    }

    @Test func arrangingOneListLeavesOtherListsAlone() throws {
        let f = try makeFixture()
        let other = try f.store.createList(name: "Other", color: .green)
        for id in [f.oldest, f.newest] { try f.store.setMembership(clipID: id, listID: other.id, isMember: true) }

        try f.store.moveListItem(clipID: f.oldest, to: f.newest, in: f.list.id)

        #expect(try f.store.listOrder(of: other.id) == [f.newest, f.oldest])
    }

    @Test func arrangingNeverChangesAnItemsOwnDate() throws {
        let f = try makeFixture()
        try f.store.moveListItem(clipID: f.oldest, to: f.newest, in: f.list.id)
        #expect(try f.store.item(id: f.oldest)?.date == base)
        #expect(ids(try f.store.items(matching: ItemQuery())) == [f.newest, f.middle, f.oldest])
    }

    @Test func restoringADeletedItemPutsItBackWhereItWas() throws {
        let f = try makeFixture()
        try f.store.moveListItem(clipID: f.oldest, to: f.newest, in: f.list.id)
        #expect(try f.order() == [f.oldest, f.newest, f.middle])

        try f.store.moveToTrash(ids: [f.oldest])
        #expect(try f.order() == [f.newest, f.middle])
        _ = try f.store.restoreFromTrash()

        #expect(try f.order() == [f.oldest, f.newest, f.middle])
    }

    @Test func settingAnOrderRenumbersMembersAndSkipsStrangers() throws {
        let f = try makeFixture()

        try f.store.setListOrder([f.middle, 9_999, f.oldest, f.newest], in: f.list.id)

        #expect(try f.order() == [f.middle, f.oldest, f.newest])
    }
}
