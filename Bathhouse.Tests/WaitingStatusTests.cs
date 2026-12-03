using System.Reflection;
using Bathhouse.Bathing;
using Bathhouse.Customers;
using Meitou.Game.Ui;
using Meitou.Simulation;

namespace Bathhouse.Tests;

/// <summary>
/// The waiting status box: what each waiting guest waits on and how long it keeps waiting, and that the box registers only where the game has the
/// hook.
/// </summary>
public sealed class WaitingStatusTests
{
    static Visit Visit(VisitPhase phase) => new() { Customer = default, Group = "g", Kind = "k", Phase = phase };

    [Fact]
    public void A_guest_at_the_counter_waits_for_check_in_until_it_gives_up()
    {
        var walking = Visit(VisitPhase.Arriving);
        var waiting = Visit(VisitPhase.Arriving);
        waiting.ArrivedAt = 10;
        waiting.Waited = 0.5;

        var wait = GuestWaits.Wait(waiting)!.Value;

        Assert.Null(GuestWaits.Wait(walking));
        Assert.Equal("Waiting: check-in", wait.Label);
        Assert.Equal("1.5 h left", wait.Value);
        Assert.Contains("gives up after 1.5 more hours", wait.Tooltip, StringComparison.Ordinal);
    }

    [Fact]
    public void Tea_and_massage_guests_wait_for_a_seat_a_bed_or_the_attendant()
    {
        var tea = Visit(VisitPhase.TeaWaiting);
        tea.TeaWait = 0.25;
        var bed = Visit(VisitPhase.Massage);
        bed.BedWait = 0.5;
        var attendant = Visit(VisitPhase.Massage);
        attendant.Lying = true;
        attendant.BedWait = 0.25;
        var rubbed = Visit(VisitPhase.Massage);
        rubbed.Lying = true;
        rubbed.BedWait = 0.25;
        rubbed.Massaged = 0.5;

        Assert.Equal(new GuestWait("a seat at the tea table", Clientele.MostWait - 0.25), GuestWaits.Wait(tea));
        Assert.Equal(new GuestWait("a massage bed", Massage.MostWait - 0.5), GuestWaits.Wait(bed));
        Assert.Equal(new GuestWait("the attendant", Massage.MostWait - 0.25), GuestWaits.Wait(attendant));
        Assert.Null(GuestWaits.Wait(rubbed));
        Assert.Null(GuestWaits.Wait(Visit(VisitPhase.TeaWaiting)));
        Assert.Null(GuestWaits.Wait(Visit(VisitPhase.Soaking)));
        Assert.Equal("0.0 h left", new GuestWait("check-in", -1).Value);
    }

    [Fact]
    public void The_box_registers_only_where_the_game_has_the_hook_and_shows_nothing_without_a_world()
    {
        var host = new UiHost();
        var status = new WaitingStatus(() => null);

        using var registered = host.Register(status);

        var hook = typeof(UiRegistration).GetMethod("AddCharacterStatus", BindingFlags.Public | BindingFlags.Instance);
        Assert.Equal(hook is not null, status.Hooked);
        Assert.Null(status.For(new CharacterId(1, 1)));
    }
}
