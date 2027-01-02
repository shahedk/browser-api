# Browser-Api: A headless Browser exposed as REST API

BrowserApi is available in docker container. We can also run it locally as a .NET Core web application. Internally, it opens pages in headless Chromium through [Playwright](https://playwright.dev/dotnet/).

The following docker command with start BrowserApi on port 8080
```
docker run -p 8080:80 shahedk/browser-api
```

To run it without Docker, install Chromium once and then start the app:
```
dotnet run --project src/Browser.WebApp -- install-browser
dotnet run --project src/Browser.WebApp
```

## Use Cases

 - **Zero setup Headless web testing**: Fast testing of web page loading without the browser. 
 - **Screenshot**: Take screen shot any web page with specified height & width.
 - **Get the raw HTML**: Access page content of any ajax web page as simple html.
 - **Execute script**: Provide javascript code when calling the API to execute scripts on any web page.

## Configuration

| Environment variable | Default | Description |
|---|---|---|
| `Browser__AllowPrivateNetworks` | `false` | Allow urls on loopback, private and link-local addresses |
| `Browser__TimeoutSeconds` | `60` | Stop loading a page after this many seconds |
| `Browser__LogToConsole` | `false` | Write the log of each request, including its url, to the server console |
| `Browser__OutputRetentionMinutes` | `60` | Delete screenshots and html files after this many minutes. `0` keeps them |
| `Browser__MaxConcurrentPages` | `4` | Pages that can be open at the same time |
| `Browser__MaxQueuedPages` | `20` | Requests that can wait for a free page. Any more get a 503 response |
| `Browser__ChromiumSandbox` | `true`, `false` in the Docker image | Run Chromium in its sandbox |

Docker's default seccomp profile blocks Chromium's sandbox, so the image turns it off. To turn it on, start the container with `-e Browser__ChromiumSandbox=true` and a [seccomp profile that allows user namespaces](https://playwright.dev/dotnet/docs/docker#crawling-and-scraping).

The API has no authentication. Connections to private networks are refused for the requested url, redirects and requests made by the page, but restrict access to the API and the container's outbound network if you expose it.
