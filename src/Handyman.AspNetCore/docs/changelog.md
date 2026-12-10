# Handyman.AspNetCore changelog

## 5.1.0 - 2026-12-10

* Add `MatcherPolicyOrder` to configure when API version matching runs relative to other matcher policies. The default order remains `0`.

## 5.0.0 - 2026-12-10

* **Breaking:** `UnversionedEndpointFallback` defaults to `Disallow`. If a request supplies an API version that no eligible endpoint accepts, unversioned endpoints no longer handle it, even when they are the only eligible routes. Set the mode to `UnversionedOnly` to keep accepting requests with a supplied version on unversioned-only routes. Requests that omit the version are unaffected by this setting.
* Add support for configuring `ApiVersionOptions` with the .NET options pattern.
* Add `SuppressInvalidApiVersionResponse` to allow fallback middleware to handle unmatched requests.
* Preserve route constraints during API version matching.
* Bind the selected endpoint's matched or default API version and validate defaults using the configured version scheme.
* List distinct API versions from eligible routes in version error responses.

## 4.1.0 - 2026-01-11

* Add `net10.0` TFM.

## 4.0.0 - 2024-11-13

* Add `net9.0` TFM.
* Remove `net7.0` TFM.
* Remove `net6.0` TFM.

## 3.8.0 - 2024-09-02

* Add static `ETagUtility` class.

## 3.7.0 - 2023-11-24

* Add `net8.0` TFM.

## 3.6.0 - 2022-11-15

* Added `net7.0` TFM.
* Removed `netcoreapp3.1` TFM.

## 3.5.0 - 2022-01-14

* Added ability to specify status code in case of invalid api version.
* Added `net6.0` TFM.
* Removed `net5.0` TFM.

## 3.4.1 - 2021-08-26

* E-tag converter fix.

## 3.4.0 - 2021-05-25

### Added

* Added `FromIfMatchHeaderAttribute` & `FromIfNoneMatchHeaderAttribute` making it possible to use custom etag action method parameter names.

### Remove

* Removed `netcoreapp3.0` support.

## 3.3.0 - 2021-05-19

### Added

* Added `IETagUtilities` so only a single dependency is required to use both `IETagComparer` & `IETagConverter`.

## 3.2.0

### Added

* Added .net5.0 TFM.

## 3.1.2

### Fixed

* Fixed null reference exception in etag validator middleware.

## 3.1.1

### Fixed

* Fixed api version routing issue.

## 3.1.0

### Added

* Added `IETagConverter`.

## 3.0.0

### Added

* Added `EnsureEquals(...)` methods to `IETagComparer`.
* Started using middleware for e-tag request validation and error handling.

### Removed

* Removed `IETagConverter` & `IETagValidator`, these are now implementation details.

### Fixed

* Returning the correct http status code if the `If-Match` header isn't provided.

## 2.0.0

### Added

* Added integration with asp.net core routing system.
* ETag convertion/comparison/validation can be replaced with custom implementations using dependency injection.

### Changed

* Changed how the default versioning scheme works.
  * Still uses the same format but requires exact major/minor match, ie `1` does not match `1.0`.

### Removed

* Removed asp.net core 2.x support.
