// References
var system = require('system');
var page = require('webpage').create();
var fs = require('fs');

var parseResult = {
    "data": [],
    "errors": [],
    "scripts": [],
    "status": "in progress",
    "screenShotFileName": "",
    "rawHtmlFileName": ""
}

try {

    if (system.args.length < 11) {
        throw new Error("Wrong number of parameters. Expecting 11, received: " + system.args.length);
    }

    // Parameters
    var url = system.args[1];
    var pageWidth = parseInt(system.args[2]);
    var pageHeight = parseInt(system.args[3]);
    var scriptName = system.args[4];
    var takeScreenShot = system.args[5];
    var saveRawHtml = system.args[6];
    var instanceId = system.args[7];
    var screenShotFolderPath = system.args[8];
    var rawHtmlFolderPath = system.args[9];
    var parsedDataFilePath = system.args[10];

    // Check for DEBUG flag
    var isDebug = true;
    if (system.args.length > 12) {
        isDebug = (system.args[12].toLowerCase() === "true");
    }

    // Browser settings
    page.viewportSize = {
        width: pageWidth,
        height: pageHeight
    };

    // DEBUG message
    if (isDebug) {
        log("Parameters: ");
        for (var i = 0; i < system.args.length; i++) {
            log("  [" + i + "] " + system.args[i]);
        }
    }

    // Load web page and execute script
    page.open(url, function (status) {
        try {

            // DEBUG message
            if (isDebug) {
                log("Opening page...");
                log("Status: " + status);
            }

            if (status !== 'success') {
                fail('Page could not be loaded: ' + url);
            } else {

                // Wait: Give the page a second to complete any internal js call, rendering etc.
                setTimeout(function () {
                    try {

                        // DEBUG message
                        if (isDebug) {
                            log("Creating data variables on page...");
                        }
                        // Create data variables
                        page.evaluate(function () {
                            window.scan_waitTime = 500;
                            window.scan_data = [];
                            window.scan_error = [];
                            window.scan_status = 'pending';
                        });

                        // DEBUG message
                        if (isDebug) {
                            log("Injecting custom script: " + scriptName);
                        }

                        // Inject script to scrap the data
                        if (page.injectJs( 'script/' + scriptName)) {

                            // DEBUG message
                            if (isDebug) {
                                log("Script injection completed.");
                            }

                            // Check if script asked for additional wait time
                            var waitTime = page.evaluate(function () {
                                if (scan_waitTime) {
                                    return scan_waitTime;
                                } else {
                                    // default wait time 100ms;
                                    return 100;
                                }
                            });

                            // DEBUG message
                            if (isDebug) {
                                log("scan_waitTime: " + waitTime);
                            }

                            setTimeout(function () {

                                // DEBUG message
                                if (isDebug) {
                                    log("Calling method to get scan data...");
                                }

                                try {
                                    // Get the data collected by the scrapping script
                                    var scanResult = page.evaluate(function () {
                                        var payload = {};
                                        payload.error = [];
                                        payload.data = scan_data;
                                        payload.status = scan_status;
                                        payload.len = scan_data ? scan_data.length : 0;
                                        payload.isFile = false;
                                        if (scan_error) {
                                            //TODO: Check error type and convert to string
                                            payload.error.push(scan_error);
                                        }
                                        return payload;
                                    });

                                    // DEBUG message
                                    if (isDebug) {
                                        log("Payload collected. " + scanResult.len);
                                    }

                                    parseResult.errors = scanResult.error;
                                    parseResult.status = scanResult.status;
                                    parseResult.count = scanResult.len;
                                    parseResult.data = scanResult.data;
                                    parseResult.instanceId = instanceId;

                                } catch (ex) {
                                    fail('Could not read the data collected by the script: ' + ex.message);
                                    return;
                                }

                                // DEBUG message
                                if (isDebug) {
                                    log("Processing payload...");
                                }


                                parseResult.scripts = parseResult.scripts || [];
                                parseResult.scripts.push(scriptName);

                                try {

                                    // Screen Shot
                                    if (isDebug) {
                                        log("Take screen shot?: ", takeScreenShot);
                                    }
                                    if (takeScreenShot.toLowerCase() === 'true') {
                                        var screenShotId = instanceId;
                                        var imgPath = screenShotFolderPath + "/" + screenShotId + '.png';
                                        if (!page.render(imgPath)) {
                                            fail('Could not save the screenshot.');
                                            return;
                                        }

                                        parseResult.screenShotFileName = imgPath;

                                        if (isDebug) {
                                            log("screenshot path: ", imgPath);
                                        }
                                    }

                                    // Save Raw HTML
                                    log("Save raw html?: ", saveRawHtml);
                                    if (saveRawHtml.toLowerCase() === 'true') {
                                        var rawHtmlContentId = instanceId;
                                        var htmlFilePath = rawHtmlFolderPath + "/" + rawHtmlContentId + '.html';
                                        fs.write(htmlFilePath, page.content, 'w');

                                        parseResult.rawHtmlFileName = htmlFilePath;

                                        if (isDebug) {
                                            log("Raw html file path: ", htmlFilePath);
                                        }
                                    }

                                    // Write the collected data last, so it includes the file names above
                                    if (isDebug) {
                                        log("Saving collected data on file:" + parsedDataFilePath);
                                    }
                                    fs.write(parsedDataFilePath, JSON.stringify(parseResult), 'w');

                                    exitBrowser(parseResult);
                                } catch (err) {
                                    fail('Could not save the result: ' + err.message);
                                }

                            }, waitTime);

                        } else {
                            fail('Failed to load parser script: ' + scriptName);
                        }
                    } catch (ex) {
                        fail(ex.message);
                    }
                }, 1000);
            }

        } catch (pageOpenError) {
            fail(pageOpenError.message);
        }
    });
}
catch (outerError) {
    fail(outerError.message);
}


function exitBrowser(result) {
    // DEBUG message
    if (isDebug && result.errors) {
        log("Errors:");
        log(JSON.stringify(result.errors));
    }

    log("$$ScriptRunner::ExitBrowser$$");

    phantom.exit();
}

// Tells PhantomJsBrowser that the request failed. Log lines start with a time,
// so text from the page can't be mistaken for this line.
function fail(message) {
    console.log("$$ScriptRunner::Failed$$" + String(message).replace(/\s+/g, ' '));
    phantom.exit(1);
}

function log(msg) {
    console.log((new Date()).toLocaleTimeString() + ": " + msg);
}