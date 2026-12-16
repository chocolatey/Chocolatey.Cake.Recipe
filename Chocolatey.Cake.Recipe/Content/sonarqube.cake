// Copyright © 2023 Chocolatey Software, Inc
//
// Licensed under the Apache License, Version 2.0 (the "License");
// you may not use this file except in compliance with the License.
//
// You may obtain a copy of the License at
//
// 	http://www.apache.org/licenses/LICENSE-2.0
//
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.

// SonarQube imports coverage from the OpenCover-format reports that Coverlet writes. The
// scanner reads the property when it starts, so the files have to be on disk by then. The
// unit test job uploads them as build artifacts, and the SonarQube job downloads them into
// the SonarQubeCoverage directory in the repository root. That directory is outside of
// code_drop on purpose, because the Clean task deletes everything in code_drop before this
// task runs. Each file is listed with its full path, since SonarQube does not document
// wildcards for this property. It returns an empty string when there are no files, so the
// property is left unset.
private string GetSonarQubeCoverageReportPaths()
{
    var coverageDirectory = BuildParameters.RootDirectoryPath.Combine("SonarQubeCoverage");

    var coverageFiles = GetFiles(coverageDirectory.FullPath + "/*.xml")
        .Select(file => MakeAbsolute(file).FullPath)
        .OrderBy(path => path)
        .ToList();

    return string.Join(",", coverageFiles);
}
BuildParameters.Tasks.InitializeSonarQubeTask = Task("Initialize-SonarQube")
    .WithCriteria(() => BuildParameters.ShouldRunSonarQube, "Skipping because SonarQube has been disabled")
    .Does(() => RequireTool(ToolSettings.SonarQubeTool, () =>
{
    var sonarQubeCredentials = SonarQubeCredentials.FetchCredentials(Context);

    var SonarQubeSettings = new SonarBeginSettings
    {
        Key     = BuildParameters.SonarQubeId,
        Version = BuildParameters.Version.InformationalVersion,
        Login   = sonarQubeCredentials.Token
    };

    if (!string.IsNullOrEmpty(BuildParameters.SonarQubeUrl))
    {
        SonarQubeSettings.Url = BuildParameters.SonarQubeUrl;
    };

    var coverageReportPaths = GetSonarQubeCoverageReportPaths();

    if (!string.IsNullOrEmpty(coverageReportPaths))
    {
        Information("Importing test coverage into SonarQube from: {0}", coverageReportPaths);
        SonarQubeSettings.OpenCoverReportsPath = coverageReportPaths;
    }
    else
    {
        Information("No coverage files were found in the SonarQubeCoverage directory, so no test coverage will be imported into SonarQube.");
    }

    SonarBegin(SonarQubeSettings);
}));

BuildParameters.Tasks.FinaliseSonarQubeTask = Task("Finalise-SonarQube")
    .WithCriteria(() => BuildParameters.ShouldRunSonarQube, "Skipping because SonarQube has been disabled")
    .IsDependentOn("Initialize-SonarQube")
    .IsDependeeOf("Package")
    .Does(() => RequireTool(ToolSettings.SonarQubeTool, () =>
{
    var sonarQubeCredentials = SonarQubeCredentials.FetchCredentials(Context);

    SonarEnd(new SonarEndSettings {
        Login = sonarQubeCredentials.Token
    });
}));