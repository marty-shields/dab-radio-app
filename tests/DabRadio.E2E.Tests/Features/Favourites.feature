Feature: Favourites
  Starring saves a station from Home's card, and a podcast show from its episode screen's top bar; the station
  and podcast lists group favourites under "Favourites".

  # The device starts with a seeded list (Given) so a scenario never waits on radio-browser.info, and no last
  # station, so Home starts empty and the scenario tunes the station itself. Both seeded stations start with
  # "E", so the letter-E section still holds one station after the other is saved.
  @smoke
  Scenario: Star a station and find it under Favourites
    Given the device holds a seeded station list
    Then I am on Home titled "DAB Radio"
    When I open Stations and select the first station
    Then the star shows unsaved
    When I star the station on Home
    Then the star shows saved
    When I open Stations
    Then the station is under the Favourites group and not under its letter
    When I go back to Home
    When I star the station on Home
    Then the star shows unsaved
    When I open Stations
    Then the station is back under its letter and the Favourites group is gone

  # The seeded show starts saved (Given), so the scenario reaches the star through the episode screen and
  # unsaves it there — the star's only home now.
  @smoke
  Scenario: The episode screen's star unsaves the show
    Given the device holds a seeded podcast show
    When I open the seeded podcast
    Then the show's star shows saved
    When I tap the show's star
    Then the show's star shows unsaved
    When I go back to the Podcasts tab
    Then the Podcasts tab shows no Favourites group
