**12.18.26**

* Player pentalty messages are now properly broadcasted
* Added null-handling for name lookups
* Fixed the server always complaining about invalid token packets
* Client monitor no longer prints snippets when the pause menu is open
* Split Session.cs and Client.cs into smaller files
* Crashed clients no longer leave a zombie player
* Crashed clients are now automatically removed after three minutes

**12.17.26**

* Server now regenerates certificates.
* Fixed a bug where the temp singleplayer server port doesn't revert after closing the server.
* Added token-based identity tracking so crashed clients can restore their progress.

**12.16.26**

* Replaced the custom encryption layer with WSS
* Added basic a basic TOFU fingerprint system
* Added a command to the server that displays it's fingerprint

**12.15.26**

* Server no longer tries to send disconnect message to disconnected clients
* Server and client "Secure" classes now share common functionality in "SecureCommon.cs"

**12.14.26**

* Started working on encrypting game traffic

**12.13.26**

* Simplified registering commands and configuration options
* Added a newline in the join message for the singleplayer server
* Made packet processing handle malformed packets
* Added a version string to the header
* Enemy point penalty can now be configured

**12.12.26**

* Changed the configuration system
* The multiplayer server port is now configurable
* The multiplayer server now says what port it is listening on
* Added a client command that displays the server's configuration

**12.9.26**

* Fixed a bug where the configured level penalty isn't used
* Added connection timeout logic
* Can now cancel most input prompts

**12.8.26**

* Migrated from using int[] to Point for representing positions
* Tiles are no longer hardcoded as integer values; I'm using an enum to represent them
* Singleplayer now uses a localhost-bound multiplayer server so I only have to maintain a single game implementation
* Interacting with enemies now has consequences
* Enemies can no longer walk over players (for real this time)
* A few other minor things I'm forgetting

**12.2.26**

* Enemies can no longer walk over players.

**12.1.26**

* Fixed a bug where the configuration option "enemies" wasn't persistently saved

**11.30.26**

* Added LOS and BFS targeting to enemies
* Made singleplayer mazes configurable

**11.29.26**

* Fixed a bug where starting the server again after stopping it doesn't properly open the monitor.
* Fixed a similar issue in the client code ^
* Added an option to generate perfect mazes in multiplayer
* Added persistent configs
* Added a list command to the client and server