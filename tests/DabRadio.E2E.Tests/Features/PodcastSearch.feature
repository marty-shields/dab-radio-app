Feature: PodcastSearch
  The Podcasts tab's Search button opens the iTunes search; a term finds shows and a show opens its episodes.

  # The search runs against the real iTunes API — no seed serves search results — so the scenario needs the
  # emulator's network, and the term is a common one that keeps returning shows.
  Scenario: A search finds shows and opens one
    Then I am on Home titled "DAB Radio"
    When I open the Podcasts tab
    And I tap the Search button
    And I search podcasts for "code"
    Then the podcast search shows at least one show
    When I open the first podcast result
    Then the episode screen shows the show's episodes