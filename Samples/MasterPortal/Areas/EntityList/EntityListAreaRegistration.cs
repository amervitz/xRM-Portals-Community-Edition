/*
  Copyright (c) Microsoft Corporation. All rights reserved.
  Licensed under the MIT License. See License.txt in the project root for license information.
*/

using System.Web.Mvc;

namespace Site.Areas.EntityList
{
	public class EntityListAreaRegistration : AreaRegistration
	{
		public override string AreaName
		{
			get { return "EntityList"; }
		}

		public override void RegisterArea(AreaRegistrationContext context)
		{
			context.MapRoute("EntityListMapSearch", "EntityList/Map/Search/{longitude}/{latitude}/{distance}/{units}/{id}", new { controller = "Map", action = "Search", longitude = UrlParameter.Optional, latitude = UrlParameter.Optional, distance = UrlParameter.Optional, units = UrlParameter.Optional, id = UrlParameter.Optional });
			context.MapRoute("EntityListCalendarLanguage", "EntityList/Calendar/{__portalScopeId__}/language.js", new { controller = "Calendar", action = "Language" });
			context.MapRoute("EntityListCalendar", "EntityList/Calendar/{__portalScopeId__}/{entityListId}/{viewId}", new { controller = "Calendar", action = "Index" });
			context.MapRoute("EntityListCalendarDownload", "EntityList/Calendar/{__portalScopeId__}/{entityListId}/{viewId}/icalendar", new { controller = "Calendar", action = "Download" });
		}
	}
}
